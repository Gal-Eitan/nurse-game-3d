using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// The balancing rules the playtests vary: penalties are applied exactly once per cause (and reported
/// through PlayerStats.PenaltyApplied), wrong items cost the survival penalty or kill the patient
/// (chance by severity, death penalty), the right item can lower the Shift Penalty, the level can cap
/// simultaneous requests, wakefulness drains over shift time and vending use is reported.
/// Patients are disabled so Update never runs; time is advanced with BasePatient.Tick.
/// Each test starts in an empty scene: a level left loaded by an earlier test (its shift timer, request
/// tracker and patients) would otherwise be found by the objects created here.
/// </summary>
public class GameplayRulesTests
{
    private const float Penalty = 12f;
    private const float WrongPenalty = 5f;

    private readonly List<Object> created = new();
    private readonly List<(PenaltyCause cause, float amount)> penalties = new();
    private SymptomData headache;
    private MedicalItemData paracetamol, bandage;
    private PlayerStats stats;
    private TreatmentRegistry rules;

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    private static readonly MethodInfo TickMethod =
        typeof(BasePatient).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Tick(BasePatient p, float dt) => TickMethod.Invoke(p, new object[] { dt });

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Scene empty = SceneManager.CreateScene("GameplayRulesTests_" + System.Guid.NewGuid().ToString("N"));
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene other = SceneManager.GetSceneAt(i);
            // Never the Test Runner's own scene: unloading it stops the run when this class runs first.
            if (other != empty && other.isLoaded && !other.name.StartsWith("InitTestScene"))
                yield return SceneManager.UnloadSceneAsync(other);
        }

        headache = Track(ScriptableObject.CreateInstance<SymptomData>());
        headache.name = "Headache";
        paracetamol = Track(ScriptableObject.CreateInstance<MedicalItemData>());
        paracetamol.itemName = "Paracetamol";
        rules = new TreatmentRegistry();
        rules.Define(headache, new[] { paracetamol });
        bandage = Track(ScriptableObject.CreateInstance<MedicalItemData>());
        bandage.itemName = "Bandage";

        stats = Track(new GameObject("Stats")).AddComponent<PlayerStats>();
        stats.PenaltyApplied += OnPenalty;
    }

    [TearDown]
    public void TearDown()
    {
        if (stats != null) stats.PenaltyApplied -= OnPenalty;
        penalties.Clear();
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();
    }

    private void OnPenalty(PenaltyCause cause, float amount) => penalties.Add((cause, amount));

    private BasePatient Patient(PatientRequestTracker tracker = null, float wrongPenalty = 0f)
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.wrongTreatmentSurvivalPenalty = wrongPenalty;
        return Patient(outcomes, tracker);
    }

    private BasePatient Patient(TreatmentOutcomeSettings outcomes, PatientRequestTracker tracker = null, int severity = 2)
    {
        var go = Track(new GameObject("Patient"));
        go.SetActive(false);
        var patient = go.AddComponent<BasePatient>();
        Set(patient, "possibleSymptoms", new List<WeightedItem<SymptomData>> { new() { item = headache, weight = 1f } });
        Set(patient, "requestDuration", 10f);
        Set(patient, "expiryPenalty", Penalty);
        Set(patient, "playerStats", stats);
        Set(patient, "requestTracker", tracker);
        Set(patient, "minRequestInterval", 1f);
        Set(patient, "maxRequestInterval", 1f);
        var profile = new PatientProfile("Test Patient", "Test", new[] { new PatientSymptom(headache, severity) });
        patient.Admit(profile, rules, outcomes);
        go.SetActive(true);
        patient.enabled = false;
        return patient;
    }

    [Test]
    public void Expiry_AppliesItsPenaltyExactlyOnce_WithItsCause()
    {
        BasePatient p = Patient();
        Assert.IsTrue(p.GenerateSpecificRequest(headache));
        Tick(p, 11f);
        Tick(p, 0.5f); // a second tick after expiry must not apply it again

        Assert.AreEqual(1, penalties.Count);
        Assert.AreEqual(PenaltyCause.ExpiredRequest, penalties[0].cause);
        Assert.AreEqual(Penalty, penalties[0].amount, 1e-4f);
        Assert.AreEqual(PlayerStats.MaxValue - Penalty, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f);
    }

    [Test]
    public void WrongItem_CostsWrongTreatmentPenalty_EmptyHandsAndRightItemDoNot()
    {
        BasePatient p = Patient(wrongPenalty: WrongPenalty);
        p.GenerateSpecificRequest(headache);

        Assert.AreEqual(TreatmentOutcome.Inspected, p.Deliver(null), "empty hands check on the patient");
        Assert.IsEmpty(penalties, "checking is free");

        Assert.IsFalse(p.TryTreat(bandage));
        Assert.AreEqual(1, penalties.Count);
        Assert.AreEqual(PenaltyCause.WrongTreatment, penalties[0].cause);
        Assert.AreEqual(WrongPenalty, penalties[0].amount, 1e-4f);
        Assert.IsTrue(p.HasActiveRequest, "a wrong item doesn't end the request");

        Assert.IsTrue(p.TryTreat(paracetamol));
        Assert.AreEqual(1, penalties.Count, "treating costs nothing");
    }

    [Test]
    public void WrongTreatmentPenalty_DefaultsToZero_SoWrongItemsAreOnlyRejected()
    {
        BasePatient p = Patient();
        p.GenerateSpecificRequest(headache);
        Assert.IsFalse(p.TryTreat(bandage));
        Assert.IsEmpty(penalties);
        Assert.AreEqual(PlayerStats.MaxValue, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal));
    }

    [Test]
    public void RightItem_LowersShiftPenalty_ByTheBonus_WithinTheBar()
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.correctTreatmentBonus = 4f;
        BasePatient p = Patient(outcomes);
        stats.ApplyDismissalPenalty(10f, PenaltyCause.Other);

        p.GenerateSpecificRequest(headache);
        Assert.AreEqual(TreatmentOutcome.Treated, p.Deliver(paracetamol));
        Assert.AreEqual(PlayerStats.MaxValue - 6f, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f);

        p.GenerateSpecificRequest(headache);
        p.Deliver(paracetamol);
        p.GenerateSpecificRequest(headache);
        p.Deliver(paracetamol);
        Assert.AreEqual(PlayerStats.MaxValue, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f, "never above the full bar");
    }

    [Test]
    public void WrongItem_Survived_CostsSurvivalPenaltyOnce_AndKeepsSymptomAndSeverity()
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.wrongTreatmentSurvivalPenalty = WrongPenalty;
        outcomes.patientDeathPenalty = 50f;
        BasePatient p = Patient(outcomes, severity: 3);
        p.GenerateSpecificRequest(headache);

        int survived = 0, died = 0;
        p.WrongTreatmentSurvived += (_, _) => survived++;
        p.Died += _ => died++;

        Assert.AreEqual(TreatmentOutcome.WrongSurvived, p.Deliver(bandage));
        Assert.AreEqual(1, survived);
        Assert.AreEqual(0, died);
        Assert.AreEqual(new[] { (PenaltyCause.WrongTreatment, WrongPenalty) }, penalties.ToArray());
        Assert.AreEqual(headache, p.CurrentSymptom);
        Assert.AreEqual(3, p.CurrentSeverity);
        Assert.IsTrue(p.HasActiveRequest);
    }

    [Test]
    public void WrongItem_Fatal_CostsDeathPenaltyOnce_AndThePatientMakesNoMoreRequests()
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.severity2DeathChance = 1f;
        outcomes.wrongTreatmentSurvivalPenalty = WrongPenalty;
        outcomes.patientDeathPenalty = 20f;

        var trackerGo = Track(new GameObject("Tracker"));
        var tracker = trackerGo.AddComponent<PatientRequestTracker>();
        BasePatient p = Patient(outcomes, tracker, severity: 2);
        tracker.Register(p);

        var removed = new List<RequestEndReason>();
        int died = 0;
        tracker.RequestRemoved += (_, reason) => removed.Add(reason);
        tracker.PatientDied += _ => died++;

        p.GenerateSpecificRequest(headache);
        Assert.AreEqual(TreatmentOutcome.Died, p.Deliver(bandage));

        Assert.AreEqual(new[] { (PenaltyCause.PatientDied, 20f) }, penalties.ToArray(), "only the death penalty");
        Assert.AreEqual(1, died);
        Assert.AreEqual(new[] { RequestEndReason.Died }, removed.ToArray());
        Assert.IsTrue(p.IsDeceased);
        Assert.IsFalse(p.HasActiveRequest);
        Assert.IsEmpty(tracker.ActiveRequests);

        Tick(p, 5f);
        Assert.IsFalse(p.HasActiveRequest, "no new requests after death");
        Assert.IsFalse(p.GenerateSpecificRequest(headache));
        Assert.AreEqual(TreatmentOutcome.NoRequest, p.Deliver(paracetamol));
    }

    [Test]
    public void DeathChance_FollowsTheSymptomsSeverity()
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.severity1DeathChance = 0f;
        outcomes.severity3DeathChance = 1f;

        BasePatient mild = Patient(outcomes, severity: 1);
        BasePatient severe = Patient(outcomes, severity: 3);
        mild.GenerateSpecificRequest(headache);
        severe.GenerateSpecificRequest(headache);

        Assert.AreEqual(TreatmentOutcome.WrongSurvived, mild.Deliver(bandage));
        Assert.AreEqual(TreatmentOutcome.Died, severe.Deliver(bandage));

        var defaults = new TreatmentOutcomeSettings();
        Assert.AreEqual(0.1f, defaults.DeathChance(1), 1e-6f);
        Assert.AreEqual(0.45f, defaults.DeathChance(2), 1e-6f);
        Assert.AreEqual(0.85f, defaults.DeathChance(3), 1e-6f);
    }

    [Test]
    public void MoreSevereSymptoms_GetLessTime_AndTurnUrgentSooner()
    {
        TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();
        outcomes.severity1TimeMultiplier = 1.5f;
        outcomes.severity2TimeMultiplier = 1f;
        outcomes.severity3TimeMultiplier = 0.5f;

        BasePatient mild = Patient(outcomes, severity: 1);
        BasePatient moderate = Patient(outcomes, severity: 2);
        BasePatient severe = Patient(outcomes, severity: 3);
        foreach (BasePatient p in new[] { mild, moderate, severe })
            p.GenerateSpecificRequest(headache);

        // Base request duration is 10 s.
        Assert.AreEqual(15f, mild.CurrentRequestDuration, 1e-4f);
        Assert.AreEqual(10f, moderate.CurrentRequestDuration, 1e-4f);
        Assert.AreEqual(5f, severe.CurrentRequestDuration, 1e-4f);
        Assert.AreEqual(5f, severe.RemainingTime, 1e-4f);
        Assert.AreEqual(1f, severe.RemainingFraction, 1e-4f);

        foreach (BasePatient p in new[] { mild, moderate, severe })
            Tick(p, 4.5f);
        Assert.AreEqual(UrgencyLevel.Critical, severe.Urgency, "0.5 of 5 s left");
        Assert.AreEqual(UrgencyLevel.Moderate, moderate.Urgency, "5.5 of 10 s left");
        Assert.AreEqual(UrgencyLevel.Stable, mild.Urgency, "10.5 of 15 s left");

        Tick(severe, 1f);
        Assert.IsFalse(severe.HasActiveRequest, "the severe request expired first");
        Assert.AreEqual(PlayerStats.MaxValue - Penalty, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f, "one expiry penalty");
        Assert.IsTrue(mild.HasActiveRequest && moderate.HasActiveRequest);

        var defaults = new TreatmentOutcomeSettings();
        Assert.Greater(defaults.TimeMultiplier(1), defaults.TimeMultiplier(2));
        Assert.Greater(defaults.TimeMultiplier(2), defaults.TimeMultiplier(3));
        Assert.AreEqual(1f, TreatmentOutcomeSettings.None().TimeMultiplier(3), "no config: the base request time");
    }

    [Test]
    public void Tracker_CapsSimultaneousRequests_AndFreesASlotWhenOneEnds()
    {
        var trackerGo = Track(new GameObject("Tracker"));
        trackerGo.SetActive(false);
        var tracker = trackerGo.AddComponent<PatientRequestTracker>();
        Set(tracker, "maxSimultaneousRequests", 1);
        trackerGo.SetActive(true);

        BasePatient a = Patient(tracker), b = Patient(tracker);
        tracker.Register(a);
        tracker.Register(b);

        Tick(a, 2f); // past the 1 s interval: requests
        Tick(b, 2f); // limit reached: waits for its next interval instead
        Assert.IsTrue(a.HasActiveRequest);
        Assert.IsFalse(b.HasActiveRequest);
        Assert.IsFalse(tracker.HasFreeRequestSlot);

        Assert.IsTrue(a.TryTreat(paracetamol));
        Assert.IsTrue(tracker.HasFreeRequestSlot);
        Tick(b, 2f);
        Assert.IsTrue(b.HasActiveRequest, "asks again once a slot is free");
    }

    [UnityTest]
    public IEnumerator Wakefulness_DrainsOverShiftTime_WithoutMoving()
    {
        float before = stats.GetValue(PlayerStats.Stat.Wakefulness);
        float energyBefore = stats.GetValue(PlayerStats.Stat.Energy);
        float until = Time.time + 0.5f;
        while (Time.time < until)
            yield return null;

        Assert.Less(stats.GetValue(PlayerStats.Stat.Wakefulness), before, "no shift timer in the scene: always drains");
        Assert.AreEqual(energyBefore, stats.GetValue(PlayerStats.Stat.Energy), "energy only drains while moving");
    }

    [Test]
    public void VendingMachine_ReportsUse_AndTheAmountRestored()
    {
        var vm = Track(new GameObject("Vending")).AddComponent<VendingMachine>();
        Set(vm, "statToRestore", VendingMachine.StatType.Wakefulness);
        Set(vm, "restoreAmount", 25f);
        stats.ApplyDismissalPenalty(0f); // no-op: keeps the stat untouched

        int uses = 0;
        float restored = 0f;
        vm.Used += _ => uses++;
        stats.ResourceRestored += (stat, amount) => { if (stat == PlayerStats.Stat.Wakefulness) restored += amount; };

        vm.Interact(stats); // already full: used, nothing restored
        Assert.AreEqual(1, uses);
        Assert.AreEqual(0f, restored);
    }
}
