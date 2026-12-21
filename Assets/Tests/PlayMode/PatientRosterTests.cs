#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Level start from the patient JSON (PatientRoster): each JSON patient gets at most one bed, beds limit the
/// patient count, the cabinets are stocked once with everything any patient may need and never change, and
/// a delivery's outcome (inspect, treat, survive, die) reaches the HUD. Each test runs in an empty scene.
/// </summary>
public class PatientRosterTests
{
    private readonly List<Object> created = new();
    private SymptomData headache, fever, nausea;
    private MedicalItemData paracetamol, ibuprofen, antiNausea, distractor;
    private TreatmentCatalog catalog;
    private PlayerStats stats;
    private PatientRequestTracker tracker;

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Scene empty = SceneManager.CreateScene("PatientRosterTests_" + System.Guid.NewGuid().ToString("N"));
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene other = SceneManager.GetSceneAt(i);
            // Never the Test Runner's own scene: unloading it stops the run when this class runs first.
            if (other != empty && other.isLoaded && !other.name.StartsWith("InitTestScene"))
                yield return SceneManager.UnloadSceneAsync(other);
        }

        headache = Symptom("Headache");
        fever = Symptom("Fever");
        nausea = Symptom("Nausea");
        paracetamol = Item("Paracetamol");
        ibuprofen = Item("Ibuprofen");
        antiNausea = Item("AntiNausea");
        distractor = Item("Distractor");
        catalog = Track(ScriptableObject.CreateInstance<TreatmentCatalog>());
        Set(catalog, "items", new List<MedicalItemData> { paracetamol, ibuprofen, antiNausea, distractor });
        Set(catalog, "symptoms", new List<SymptomData> { headache, fever, nausea });

        var systems = Track(new GameObject("Systems"));
        stats = systems.AddComponent<PlayerStats>();
        tracker = systems.AddComponent<PatientRequestTracker>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();
    }

    // ------------------------------------------------------------ helpers

    private SymptomData Symptom(string id)
    {
        var s = Track(ScriptableObject.CreateInstance<SymptomData>());
        s.name = id;
        return s;
    }

    private MedicalItemData Item(string id)
    {
        var item = Track(ScriptableObject.CreateInstance<MedicalItemData>());
        item.name = id;
        item.itemName = id;
        return item;
    }

    // Headache: Paracetamol or Ibuprofen (severity 1). Fever: Paracetamol (2). Nausea: AntiNausea (3).
    private const string FivePatients = @"{ ""patients"": [
        { ""patientName"": ""Ann"", ""diseaseName"": ""Migraine"", ""possibleSymptoms"": [
            { ""symptomName"": ""Headache"", ""severity"": 1, ""treatments"": [ ""Paracetamol"", ""Ibuprofen"" ] } ] },
        { ""patientName"": ""Ben"", ""diseaseName"": ""Flu"", ""possibleSymptoms"": [
            { ""symptomName"": ""Fever"", ""severity"": 2, ""treatments"": [ ""Paracetamol"" ] } ] },
        { ""patientName"": ""Cy"", ""diseaseName"": ""Flu"", ""possibleSymptoms"": [
            { ""symptomName"": ""Fever"", ""severity"": 2, ""treatments"": [ ""Paracetamol"" ] } ] },
        { ""patientName"": ""Dee"", ""diseaseName"": ""Migraine"", ""possibleSymptoms"": [
            { ""symptomName"": ""Headache"", ""severity"": 1, ""treatments"": [ ""Paracetamol"", ""Ibuprofen"" ] } ] },
        { ""patientName"": ""Eve"", ""diseaseName"": ""Food poisoning"", ""possibleSymptoms"": [
            { ""symptomName"": ""Nausea"", ""severity"": 3, ""treatments"": [ ""AntiNausea"" ] } ] }
    ] }";

    private GameConfigSO Config(string json, int initialPatients = 0, TreatmentOutcomeSettings outcomes = null, bool randomize = true)
    {
        var config = Track(ScriptableObject.CreateInstance<GameConfigSO>());
        Set(config, "patientData", Track(new TextAsset(json)));
        Set(config, "catalog", catalog);
        Set(config, "initialPatientCount", initialPatients);
        Set(config, "randomizePatientAssignment", randomize);
        Set(config, "outcomes", outcomes ?? TreatmentOutcomeSettings.None());
        return config;
    }

    private BasePatient Bed(string room)
    {
        var go = Track(new GameObject(room));
        go.SetActive(false);
        go.AddComponent<NurseInteractable>();
        var patient = go.AddComponent<BasePatient>();
        Set(patient, "roomName", room);
        Set(patient, "playerStats", stats);
        Set(patient, "requestTracker", tracker);
        go.AddComponent<PatientTreatmentReceiver>();
        patient.enabled = false; // no automatic requests: tests create them
        go.SetActive(true);
        return patient;
    }

    private MedicalContainer Cabinet(string name, params MedicalItemData[] authored)
    {
        var go = Track(new GameObject(name));
        go.SetActive(false);
        go.AddComponent<NurseInteractable>();
        var cabinet = go.AddComponent<MedicalContainer>();
        Set(cabinet, "availableItems", new List<MedicalItemData>(authored));
        go.SetActive(true);
        return cabinet;
    }

    private PatientRoster Roster(GameConfigSO config)
    {
        var go = Track(new GameObject("PatientRoster"));
        go.SetActive(false);
        var roster = go.AddComponent<PatientRoster>();
        Set(roster, "config", config);
        go.SetActive(true); // Awake: load, stock the cabinets, admit the beds
        return roster;
    }

    private static List<MedicalItemData> Snapshot(params MedicalContainer[] cabinets) =>
        cabinets.SelectMany(c => c.AvailableItems).ToList();

    private static void StartRequest(BasePatient patient) => Assert.IsTrue(patient.GenerateSpecificRequest(First(patient)));

    private static SymptomData First(BasePatient patient) =>
        ((List<WeightedItem<SymptomData>>)typeof(BasePatient)
            .GetField("possibleSymptoms", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(patient))[0].item;

    // ------------------------------------------------------------ assignment

    [Test]
    public void EachJsonPatientGetsAtMostOneBed()
    {
        BasePatient[] beds = { Bed("Room 1"), Bed("Room 2"), Bed("Room 3") };
        PatientRoster roster = Roster(Config(FivePatients));

        Assert.AreEqual(3, roster.AdmittedPatients.Count);
        CollectionAssert.AllItemsAreUnique(beds.Select(b => b.PatientName), "no JSON patient appears twice");
        CollectionAssert.IsSubsetOf(beds.Select(b => b.PatientName), new[] { "Ann", "Ben", "Cy", "Dee", "Eve" });
        Assert.AreEqual(2, roster.UnassignedPatientCount);
        Assert.That(beds.All(b => b.IsAdmitted && b.gameObject.activeSelf));
    }

    [Test]
    public void APatientsSymptomsAndSeverities_ComeFromItsJsonEntry()
    {
        BasePatient bed = Bed("Room 1");
        Roster(Config(FivePatients));

        SymptomData symptom = First(bed);
        int expected = symptom == headache ? 1 : symptom == fever ? 2 : 3;
        Assert.IsTrue(bed.GenerateSpecificRequest(symptom));
        Assert.AreEqual(expected, bed.CurrentSeverity);
        Assert.IsNotEmpty(bed.DiseaseName);
    }

    [Test]
    public void ActivePatients_NeverExceedBedsOrJsonPatients()
    {
        BasePatient[] beds = { Bed("Room 1"), Bed("Room 2"), Bed("Room 3") };
        string twoPatients = PatientDataTestJson.Take(FivePatients, 2);

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no patient left"));
        PatientRoster roster = Roster(Config(twoPatients));

        Assert.AreEqual(2, roster.AdmittedPatients.Count);
        Assert.AreEqual(1, beds.Count(b => !b.gameObject.activeSelf), "the third bed stays empty");
        Assert.AreEqual(2, tracker.Patients.Count(p => p.gameObject.activeInHierarchy));
    }

    [Test]
    public void InitialPatientCount_LimitsHowManyBedsAreFilled()
    {
        BasePatient[] beds = { Bed("Room 1"), Bed("Room 2"), Bed("Room 3") };

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no patient left"));
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no patient left"));
        PatientRoster roster = Roster(Config(FivePatients, initialPatients: 1));

        Assert.AreEqual(1, roster.AdmittedPatients.Count);
        Assert.AreEqual(1, beds.Count(b => b.gameObject.activeSelf));
    }

    [UnityTest]
    public IEnumerator APatientAddedLater_GetsAnUnusedJsonPatient()
    {
        BasePatient first = Bed("Room 1");
        PatientRoster roster = Roster(Config(FivePatients));

        BasePatient late = Bed("Room 9");
        late.enabled = true; // Start admits it
        yield return null;

        Assert.IsTrue(late.IsAdmitted);
        Assert.AreNotEqual(first.PatientName, late.PatientName);
        Assert.AreEqual(3, roster.UnassignedPatientCount);
    }

    // ------------------------------------------------------------ cabinets

    [Test]
    public void Cabinets_AreStockedAtStart_WithOnlyTheAdmittedPatientsTreatments()
    {
        // The designer listed Paracetamol and an item no patient needs in the pharmacy, Anti-Nausea in the supply room.
        MedicalContainer pharmacy = Cabinet("Pharmacy", paracetamol, distractor);
        MedicalContainer supply = Cabinet("Supply", antiNausea);
        Bed("Room 1"); // JSON order: Ann (Headache: Paracetamol or Ibuprofen); nobody with Nausea gets a bed
        PatientRoster roster = Roster(Config(FivePatients, randomize: false));

        CollectionAssert.AreEquivalent(new[] { paracetamol, ibuprofen }, Snapshot(pharmacy, supply));
        CollectionAssert.AreEquivalent(roster.Inventory, Snapshot(pharmacy, supply));
        CollectionAssert.AllItemsAreUnique(Snapshot(pharmacy, supply));
        CollectionAssert.Contains(pharmacy.AvailableItems, paracetamol, "the pharmacy keeps its item");
        CollectionAssert.DoesNotContain(Snapshot(pharmacy, supply), antiNausea, "no admitted patient needs Anti-Nausea");

        foreach (MedicalItemData item in Snapshot(pharmacy, supply))
            Assert.IsTrue(roster.Registry.CanTreat(item, headache), item.itemName + " treats Ann's headache");

        CollectionAssert.AreEquivalent(new[] { headache }, roster.AdmittedSymptoms, "the Treats: lines name only Ann's symptoms");
        Assert.AreEqual("Treats: Headache", MedicalItemText.TreatsLine(paracetamol, roster.Registry, roster.AdmittedSymptoms),
            "Paracetamol also treats Fever, but nobody admitted has it");
    }

    [Test]
    public void Cabinets_StayTheSame_AfterTreatmentsAndDeaths()
    {
        var deadly = TreatmentOutcomeSettings.None();
        deadly.severity1DeathChance = deadly.severity2DeathChance = deadly.severity3DeathChance = 1f;
        MedicalContainer closet = Cabinet("Closet");
        BasePatient a = Bed("Room 1"), b = Bed("Room 2");
        Roster(Config(FivePatients, outcomes: deadly));
        List<MedicalItemData> before = Snapshot(closet);

        StartRequest(a);
        MedicalItemData cure = closet.AvailableItems.First(i => a.CanBeTreatedBy(i));
        Assert.AreEqual(TreatmentOutcome.Treated, a.Deliver(cure));
        CollectionAssert.AreEqual(before, Snapshot(closet), "after a treatment");

        StartRequest(b);
        MedicalItemData wrong = closet.AvailableItems.First(i => !b.CanBeTreatedBy(i));
        Assert.AreEqual(TreatmentOutcome.Died, b.Deliver(wrong));
        CollectionAssert.AreEqual(before, Snapshot(closet), "after a death");

        Assert.IsTrue(closet.TryRemove(cure), "taking an item never uses up a cabinet's stock");
        CollectionAssert.AreEqual(before, Snapshot(closet));
    }

    [UnityTest]
    public IEnumerator APatientAddedLater_GetsTheirMedicationsStocked_InTheirAuthoredCabinet()
    {
        MedicalContainer pharmacy = Cabinet("Pharmacy", paracetamol, ibuprofen);
        MedicalContainer supply = Cabinet("Supply", antiNausea);
        for (int i = 1; i <= 4; i++)
            Bed("Room " + i); // Ann, Ben, Cy, Dee: Headache and Fever only
        PatientRoster roster = Roster(Config(FivePatients, randomize: false));
        CollectionAssert.IsEmpty(supply.AvailableItems);
        List<MedicalItemData> pharmacyBefore = Snapshot(pharmacy);

        BasePatient late = Bed("Room 5"); // Eve: Nausea
        late.enabled = true;
        yield return null;

        Assert.AreEqual("Eve", late.PatientName);
        CollectionAssert.AreEqual(new[] { antiNausea }, supply.AvailableItems, "back in the cabinet the scene lists it in");
        CollectionAssert.AreEqual(pharmacyBefore, Snapshot(pharmacy), "the rest of the stock is unchanged");
        CollectionAssert.Contains(roster.Inventory, antiNausea);
    }

    // ------------------------------------------------------------ restart

    [UnityTest]
    public IEnumerator ANewLevelSession_StartsFresh()
    {
        GameConfigSO config = Config(FivePatients.Replace(@"""Ibuprofen""", @"""Aspirin"""), randomize: false); // Ann (Headache: Paracetamol or Aspirin) gets the bed
        Bed("Room 1");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Unknown medication id \"Aspirin\""));
        PatientRoster first = Roster(config);
        MedicalItemData firstAspirin = first.Inventory.Single(i => i.IsRuntimeFallback);
        Object.Destroy(first.gameObject);
        yield return null;
        yield return null;
        Assert.IsTrue(firstAspirin == null, "the session's runtime items are released");

        BasePatient bed = Bed("Room 2");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Unknown medication id \"Aspirin\""));
        PatientRoster second = Roster(config);

        Assert.AreEqual(4, second.UnassignedPatientCount, "the pool starts full again");
        Assert.IsTrue(bed.IsAdmitted);
        Assert.IsNotNull(second.Inventory.Single(i => i.IsRuntimeFallback));
    }

    // ------------------------------------------------------------ delivery and HUD

    [UnityTest]
    public IEnumerator Delivery_InspectsTreatsAndRejects_ThroughTheHud()
    {
        var outcomes = TreatmentOutcomeSettings.None();
        outcomes.wrongTreatmentSurvivalPenalty = 3f;
        MedicalContainer closet = Cabinet("Closet");
        BasePatient patient = Bed("Room 1");
        Roster(Config(PatientDataTestJson.Take(FivePatients, 1), outcomes: outcomes)); // Ann: Headache, severity 1

        var hud = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/HUD/GameplayHUD.prefab")));
        var panel = hud.GetComponentInChildren<PatientInspectionPanel>(true);
        var confirmation = hud.GetComponentInChildren<TreatmentConfirmationOnGUI>(true);
        var nurse = Track(new GameObject("Nurse"));
        var carrier = nurse.AddComponent<NurseItemCarrier>();
        var receiver = patient.GetComponent<PatientTreatmentReceiver>();
        yield return null;

        Assert.IsTrue(patient.GenerateSpecificRequest(headache));

        // Empty hands: the symptom and its severity, nothing about treatments.
        Assert.AreEqual(TreatmentOutcome.Inspected, receiver.Receive(carrier));
        Assert.IsTrue(panel.IsOpen);
        Assert.AreEqual("Symptom: Headache", panel.ShownSymptom);
        Assert.AreEqual("Severity: 1 — Mild", panel.ShownSeverity);
        Assert.IsNull(panel.ShownNotice);
        foreach (MedicalItemData item in closet.AvailableItems)
            StringAssert.DoesNotContain(item.itemName, panel.ShownSymptom + panel.ShownSeverity);

        // Checking again closes it.
        receiver.Receive(carrier);
        Assert.IsFalse(panel.IsOpen);

        // Wrong item: used up, survival penalty once, panel reopens with the same symptom and a try-again note.
        carrier.TryHold(antiNausea);
        Assert.AreEqual(TreatmentOutcome.WrongSurvived, receiver.Receive(carrier));
        Assert.IsFalse(carrier.IsHolding, "a delivered item is used up");
        Assert.AreEqual(3f, PlayerStats.MaxValue - stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f);
        Assert.IsTrue(panel.IsOpen);
        Assert.AreEqual("Symptom: Headache", panel.ShownSymptom);
        Assert.IsNotNull(panel.ShownNotice);
        StringAssert.DoesNotContain("Paracetamol", panel.ShownNotice);

        // Either valid medication treats it; the panel closes and the OnGUI confirmation shows.
        carrier.TryHold(ibuprofen);
        Assert.AreEqual(TreatmentOutcome.Treated, receiver.Receive(carrier));
        Assert.IsFalse(carrier.IsHolding);
        Assert.IsFalse(panel.IsOpen);
        StringAssert.Contains(patient.PatientName, confirmation.ShownMessage);
        Assert.AreEqual(3f, PlayerStats.MaxValue - stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f, "no extra penalty");
    }
}

/// <summary>Cuts the test JSON down to its first patients.</summary>
internal static class PatientDataTestJson
{
    public static string Take(string json, int count)
    {
        PatientDataFile file = JsonUtility.FromJson<PatientDataFile>(json);
        file.patients = file.patients.Take(count).ToList();
        return JsonUtility.ToJson(file);
    }
}
#endif
