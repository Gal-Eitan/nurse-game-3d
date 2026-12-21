using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Patient request behaviour. Patients are disabled so Update never runs; tests advance
/// time with BasePatient.Tick for deterministic urgency/expiry checks.
/// </summary>
public class PatientRequestTests
{
    private readonly List<Object> created = new();

    private SymptomData headache, rash;
    private MedicalItemData paracetamol, ointment, antihistamine, bandage;
    private PlayerStats stats;
    private TreatmentRegistry rules;

    [SetUp]
    public void SetUp()
    {
        headache = Track(Symptom("Headache"));
        rash = Track(Symptom("Rash"));
        paracetamol = Track(Item("Paracetamol"));
        ointment = Track(Item("Ointment"));
        antihistamine = Track(Item("Antihistamine"));
        bandage = Track(Item("Bandage"));

        // What the level's JSON would say: Headache <- Paracetamol; Rash <- Ointment or Antihistamine.
        rules = new TreatmentRegistry();
        rules.Define(headache, new[] { paracetamol });
        rules.Define(rash, new[] { ointment, antihistamine });

        stats = Track(new GameObject("Stats")).AddComponent<PlayerStats>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();
    }

    // ------------------------------------------------------------ helpers

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    private static SymptomData Symptom(string id)
    {
        var s = ScriptableObject.CreateInstance<SymptomData>();
        s.name = id;
        return s;
    }

    private static MedicalItemData Item(string name)
    {
        var item = ScriptableObject.CreateInstance<MedicalItemData>();
        item.name = name;
        item.itemName = name;
        return item;
    }

    /// <summary>Configures a patient before Awake, then activates it with Update disabled.</summary>
    private BasePatient Patient(SymptomData symptom, float duration = 100f, float penalty = 10f)
    {
        return PatientWithPool(new[] { (symptom, 1f) }, duration, penalty);
    }

    private BasePatient PatientWithPool((SymptomData, float)[] pool, float duration = 100f, float penalty = 10f)
    {
        var go = Track(new GameObject("Patient"));
        go.SetActive(false);
        var patient = go.AddComponent<BasePatient>();

        var symptoms = new List<WeightedItem<SymptomData>>();
        foreach ((SymptomData s, float w) in pool)
            symptoms.Add(new WeightedItem<SymptomData> { item = s, weight = w });

        Set(patient, "possibleSymptoms", symptoms);
        Set(patient, "requestDuration", duration);
        Set(patient, "expiryPenalty", penalty);
        Set(patient, "playerStats", stats);
        Set(patient, "minRequestInterval", 1f);
        Set(patient, "maxRequestInterval", 1f);
        Set(patient, "tutorialSymptom", headache);
        patient.Admit(null, rules, TreatmentOutcomeSettings.None()); // keeps the pool above; no deaths or penalties
        patient.enabled = false; // no Update: time only moves via Tick
        go.SetActive(true);
        return patient;
    }

    private float Penalty => PlayerStats.MaxValue - stats.GetValue(PlayerStats.Stat.DistanceFromDismissal);

    // ------------------------------------------------------------ tests

    [UnityTest]
    public IEnumerator AutomaticRequest_PicksSymptomFromPool()
    {
        BasePatient p = Patient(rash);
        yield return null;

        Set(p, "requestTimer", 0.5f);
        p.Tick(1f);

        Assert.AreEqual(rash, p.CurrentSymptom);
        Assert.IsTrue(p.HasDeadline);
        Assert.AreEqual(UrgencyLevel.Stable, p.Urgency);
    }

    [UnityTest]
    public IEnumerator CorrectTreatment_ResolvesRequest()
    {
        BasePatient p = Patient(headache);
        yield return null;
        p.GenerateSpecificRequest(headache);

        int fulfilled = 0, resolved = 0;
        p.onRequestFulfilled.AddListener(() => fulfilled++);
        p.RequestResolved += _ => resolved++;

        Assert.IsTrue(p.TryTreat(paracetamol));
        Assert.IsFalse(p.HasActiveRequest);
        Assert.AreEqual(1, fulfilled);
        Assert.AreEqual(1, resolved);
        Assert.AreEqual(0f, Penalty, 0.001f);
    }

    [UnityTest]
    public IEnumerator AnyValidTreatment_ResolvesSymptomWithSeveralTreatments()
    {
        BasePatient p = Patient(rash);
        yield return null;

        p.GenerateSpecificRequest(rash);
        Assert.IsTrue(p.TryTreat(antihistamine));

        p.GenerateSpecificRequest(rash);
        Assert.IsTrue(p.TryTreat(ointment));
    }

    [UnityTest]
    public IEnumerator WrongTreatment_KeepsRequest_NoPenalty()
    {
        BasePatient p = Patient(headache);
        yield return null;
        p.GenerateSpecificRequest(headache);

        var rejected = new List<ItemData>();
        int fulfilled = 0, inspected = 0;
        p.TreatmentRejected += (_, item) => rejected.Add(item);
        p.Inspected += _ => inspected++;
        p.onRequestFulfilled.AddListener(() => fulfilled++);

        Assert.AreEqual(TreatmentOutcome.WrongSurvived, p.Deliver(ointment)); // treats something else
        Assert.IsFalse(p.TryTreat(bandage));                                  // treats nothing
        Assert.AreEqual(TreatmentOutcome.Inspected, p.Deliver(null));        // empty hands: a check, not a treatment

        Assert.AreEqual(headache, p.CurrentSymptom);
        Assert.AreEqual(0, fulfilled);
        Assert.AreEqual(1, inspected);
        Assert.AreEqual(new ItemData[] { ointment, bandage }, rejected.ToArray());
        Assert.AreEqual(0f, Penalty, 0.001f);
    }

    [UnityTest]
    public IEnumerator Urgency_ProgressesThroughLevels_OncePerChange()
    {
        BasePatient p = Patient(headache, 100f);
        yield return null;
        p.GenerateSpecificRequest(headache);

        var changes = new List<UrgencyLevel>();
        p.UrgencyChanged += (_, level) => changes.Add(level);

        // Default thresholds: Moderate <= 60%, Urgent <= 35%, Critical <= 15% remaining.
        p.Tick(30f); Assert.AreEqual(UrgencyLevel.Stable, p.Urgency);   // 70% left
        p.Tick(11f); Assert.AreEqual(UrgencyLevel.Moderate, p.Urgency); // 59%
        p.Tick(5f); Assert.AreEqual(UrgencyLevel.Moderate, p.Urgency);  // 54%, no new event
        p.Tick(20f); Assert.AreEqual(UrgencyLevel.Urgent, p.Urgency);   // 34%
        p.Tick(20f); Assert.AreEqual(UrgencyLevel.Critical, p.Urgency); // 14%

        CollectionAssert.AreEqual(
            new[] { UrgencyLevel.Moderate, UrgencyLevel.Urgent, UrgencyLevel.Critical }, changes);
        Assert.AreEqual(14f, p.RemainingTime, 0.001f);
    }

    [UnityTest]
    public IEnumerator Urgency_UsesConfiguredThresholds()
    {
        var settings = Track(ScriptableObject.CreateInstance<UrgencySettings>());
        Set(settings, "moderateAtOrBelow", 0.9f);
        Set(settings, "urgentAtOrBelow", 0.8f);
        Set(settings, "criticalAtOrBelow", 0.7f);

        BasePatient p = Patient(headache, 10f);
        Set(p, "urgencySettings", settings);
        yield return null;
        p.GenerateSpecificRequest(headache);

        p.Tick(1.5f); Assert.AreEqual(UrgencyLevel.Moderate, p.Urgency); // 85%
        p.Tick(1f); Assert.AreEqual(UrgencyLevel.Urgent, p.Urgency);     // 75%
        p.Tick(1f); Assert.AreEqual(UrgencyLevel.Critical, p.Urgency);   // 65%
        Assert.AreEqual("Critical", settings.GetLabel(UrgencyLevel.Critical));
    }

    [UnityTest]
    public IEnumerator Expiry_ClearsRequest_AppliesSerializedPenaltyOnce()
    {
        BasePatient p = Patient(headache, 5f, 12.5f);
        yield return null;
        p.DisableAutomaticRequests(); // isolate expiry from the next automatic request
        p.GenerateSpecificRequest(headache);

        int expired = 0, unityExpired = 0, fulfilled = 0;
        p.RequestExpired += _ => expired++;
        p.onRequestExpired.AddListener(() => unityExpired++);
        p.onRequestFulfilled.AddListener(() => fulfilled++);

        p.Tick(4.9f);
        Assert.IsTrue(p.HasActiveRequest);
        p.Tick(0.2f);
        p.Tick(10f); // further ticks must not expire again

        Assert.IsFalse(p.HasActiveRequest);
        Assert.AreEqual(1, expired);
        Assert.AreEqual(1, unityExpired);
        Assert.AreEqual(0, fulfilled);
        Assert.AreEqual(12.5f, Penalty, 0.001f);
        Assert.IsFalse(p.TryTreat(paracetamol), "expired request can't be treated");
    }

    [UnityTest]
    public IEnumerator Expiry_ThenNextAutomaticRequestStartsFresh()
    {
        BasePatient p = Patient(headache, 5f, 10f);
        yield return null;
        p.GenerateSpecificRequest(headache);

        p.Tick(5.1f);           // expires; next request due in 1 s (test interval)
        Assert.IsFalse(p.HasActiveRequest);
        p.Tick(1.1f);           // new automatic request

        Assert.IsTrue(p.HasActiveRequest);
        Assert.AreEqual(5f, p.RemainingTime, 0.001f, "new request gets the full serialized duration");
        Assert.AreEqual(UrgencyLevel.Stable, p.Urgency);
        Assert.AreEqual(10f, Penalty, 0.001f, "only the first request was penalised");
    }

    [UnityTest]
    public IEnumerator TutorialRequest_NeverExpires()
    {
        BasePatient p = Patient(rash, 5f);
        yield return null;

        p.GenerateTutorialRequest();
        p.Tick(1000f);

        Assert.AreEqual(headache, p.CurrentSymptom);
        Assert.IsFalse(p.HasDeadline);
        Assert.AreEqual(UrgencyLevel.Stable, p.Urgency);
        Assert.AreEqual(0f, Penalty, 0.001f);
    }

    [UnityTest]
    public IEnumerator LiveOpsMultiplier_UsesSymptomIds_AndDoesNotCompound()
    {
        BasePatient p = PatientWithPool(new[] { (headache, 2f), (rash, 3f) });
        yield return null;

        var config = new LiveConfigData();
        config.activeEvent.modifiers.itemsRequestsMultiplier["Rash"] = 2f;

        p.UpdateRequestsWeightsMultipiers(config);
        p.UpdateRequestsWeightsMultipiers(config);

        var pool = (List<WeightedItem<SymptomData>>)typeof(BasePatient)
            .GetField("possibleSymptoms", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p);
        Assert.AreEqual(2f, pool[0].weight, 0.001f);
        Assert.AreEqual(6f, pool[1].weight, 0.001f);
    }

    [UnityTest]
    public IEnumerator Receiver_UsesUpAnyDeliveredItem_AndInspectsWithEmptyHands()
    {
        BasePatient p = Patient(headache);
        p.gameObject.SetActive(false);
        p.gameObject.AddComponent<NurseInteractable>();
        p.gameObject.AddComponent<PatientTreatmentReceiver>();
        p.gameObject.SetActive(true);
        yield return null;
        p.GenerateSpecificRequest(headache);

        var nurse = Track(new GameObject("Nurse"));
        var carrier = nurse.AddComponent<NurseItemCarrier>();
        var interactable = p.GetComponent<NurseInteractable>();
        Assert.AreEqual("Treat Patient", interactable.prompt);

        int inspected = 0;
        p.Inspected += _ => inspected++;
        interactable.Interact(nurse);
        Assert.AreEqual(1, inspected, "empty hands check on the patient");

        carrier.TryHold(ointment);
        interactable.Interact(nurse);
        Assert.IsNull(carrier.HeldItem, "a wrong item is used up too");
        Assert.IsTrue(p.HasActiveRequest, "the patient survived (no death chance here) and still needs treating");

        carrier.TryHold(paracetamol);
        interactable.Interact(nurse);
        Assert.IsNull(carrier.HeldItem, "correct item is used up");
        Assert.IsFalse(p.HasActiveRequest);
        Assert.AreEqual("Check on Patient", interactable.prompt);
    }

    [UnityTest]
    public IEnumerator Tracker_RegistersLatePatients_AndDestroyedOnesAsRemoved()
    {
        var tracker = Track(new GameObject("Tracker")).AddComponent<PatientRequestTracker>();
        yield return null;
        BasePatient late = Patient(headache); // created after the tracker
        yield return null;

        var removed = new List<RequestEndReason>();
        tracker.RequestRemoved += (_, r) => removed.Add(r);

        late.GenerateSpecificRequest(headache);
        CollectionAssert.AreEqual(new[] { late }, tracker.ActiveRequests);

        Object.Destroy(late.gameObject);
        yield return null;

        CollectionAssert.IsEmpty(tracker.ActiveRequests);
        CollectionAssert.AreEqual(new[] { RequestEndReason.Removed }, removed);
    }

    [UnityTest]
    public IEnumerator Tracker_FollowsActiveRequests()
    {
        BasePatient a = Patient(headache, 5f);
        BasePatient b = Patient(rash, 5f);
        var tracker = Track(new GameObject("Tracker")).AddComponent<PatientRequestTracker>();
        yield return null;

        var removed = new List<RequestEndReason>();
        int updated = 0;
        tracker.RequestRemoved += (_, r) => removed.Add(r);
        tracker.RequestUpdated += _ => updated++;

        a.GenerateSpecificRequest(headache);
        b.GenerateSpecificRequest(rash);
        CollectionAssert.AreEquivalent(new[] { a, b }, tracker.ActiveRequests);

        a.Tick(4f); // 20% left -> Moderate then Urgent in one step = one change
        Assert.AreEqual(1, updated);

        a.TryTreat(paracetamol);
        b.Tick(10f);

        CollectionAssert.IsEmpty(tracker.ActiveRequests);
        CollectionAssert.AreEqual(new[] { RequestEndReason.Treated, RequestEndReason.Expired }, removed);
    }
}
