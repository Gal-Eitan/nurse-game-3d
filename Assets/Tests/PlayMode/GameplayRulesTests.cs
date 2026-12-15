using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// The balancing rules the playtests vary: penalties are applied exactly once per cause (and reported
/// through PlayerStats.PenaltyApplied), wrong items cost wrongTreatmentPenalty, the level can cap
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
            if (other != empty && other.isLoaded)
                yield return SceneManager.UnloadSceneAsync(other);
        }

        headache = Track(ScriptableObject.CreateInstance<SymptomData>());
        headache.name = "Headache";
        paracetamol = Track(ScriptableObject.CreateInstance<MedicalItemData>());
        paracetamol.itemName = "Paracetamol";
        Set(paracetamol, "treatedSymptoms", new List<SymptomData> { headache });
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
        var go = Track(new GameObject("Patient"));
        go.SetActive(false);
        var patient = go.AddComponent<BasePatient>();
        Set(patient, "possibleSymptoms", new List<WeightedItem<SymptomData>> { new() { item = headache, weight = 1f } });
        Set(patient, "requestDuration", 10f);
        Set(patient, "expiryPenalty", Penalty);
        Set(patient, "wrongTreatmentPenalty", wrongPenalty);
        Set(patient, "playerStats", stats);
        Set(patient, "requestTracker", tracker);
        Set(patient, "minRequestInterval", 1f);
        Set(patient, "maxRequestInterval", 1f);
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

        Assert.IsFalse(p.TryTreat(null), "empty hands");
        Assert.IsEmpty(penalties, "empty-handed attempts are free");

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
