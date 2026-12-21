#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// A level JSON that names a medication (or symptom) with no asset in the catalog: the loader makes a runtime
/// stand-in, and the whole loop still works with it — cabinet stock, the cabinet menu, carrying, the held-item
/// slot, treating, the HUD — using the real catalog, config icon and HUD prefab. Each test runs in an empty scene.
/// </summary>
public class UnknownMedicationTests
{
    private readonly List<Object> created = new();
    private TreatmentCatalog catalog;
    private GameConfigSO levelConfig;
    private PlayerStats stats;
    private PatientRequestTracker tracker;
    private MedicalContainerUI ui;
    private HeldItemView heldView;
    private PatientInspectionPanel inspection;
    private PatientMonitorPanel monitor;
    private TreatmentConfirmationOnGUI confirmation;
    private GameObject nurse;
    private NurseItemCarrier carrier;

    // Ann: Headache, only treatable by "Aspirin" (no asset). Ben: Fever, by Aspirin or Paracetamol, and
    // "Hiccups" (no asset) by Paracetamol.
    private const string Json = @"{ ""patients"": [
        { ""patientName"": ""Ann"", ""diseaseName"": ""Migraine"", ""possibleSymptoms"": [
            { ""symptomName"": ""Headache"", ""severity"": 3, ""treatments"": [ ""Aspirin"" ] } ] },
        { ""patientName"": ""Ben"", ""diseaseName"": ""Flu"", ""possibleSymptoms"": [
            { ""symptomName"": ""Fever"", ""severity"": 2, ""treatments"": [ ""aspirin"", ""Paracetamol"" ] },
            { ""symptomName"": ""Hiccups"", ""severity"": 1, ""treatments"": [ ""Paracetamol"" ] } ] }
    ] }";

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.IsNotNull(asset, "Missing " + path);
        return asset;
    }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    private MedicalItemData Item(string file) => Load<MedicalItemData>($"Assets/Data/Items/{file}.asset");
    private SymptomData Symptom(string file) => Load<SymptomData>($"Assets/Data/Symptoms/{file}.asset");

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Scene empty = SceneManager.CreateScene("UnknownMedicationTests_" + System.Guid.NewGuid().ToString("N"));
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene other = SceneManager.GetSceneAt(i);
            if (other != empty && other.isLoaded && !other.name.StartsWith("InitTestScene"))
                yield return SceneManager.UnloadSceneAsync(other);
        }

        catalog = Load<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        levelConfig = Load<GameConfigSO>("Assets/Data/Levels/EasyGameConfig.asset");

        var systems = Track(new GameObject("Systems"));
        stats = systems.AddComponent<PlayerStats>();
        systems.AddComponent<ShiftTimer>();
        tracker = systems.AddComponent<PatientRequestTracker>();

        nurse = Track(new GameObject("Nurse"));
        carrier = nurse.AddComponent<NurseItemCarrier>();

        var hud = Track(Object.Instantiate(Load<GameObject>("Assets/UI/HUD/GameplayHUD.prefab")));
        ui = hud.GetComponentInChildren<MedicalContainerUI>(true);
        heldView = hud.GetComponentInChildren<HeldItemView>(true);
        inspection = hud.GetComponentInChildren<PatientInspectionPanel>(true);
        monitor = hud.GetComponentInChildren<PatientMonitorPanel>(true);
        confirmation = hud.GetComponentInChildren<TreatmentConfirmationOnGUI>(true);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();
    }

    private GameConfigSO Config(string json, Sprite fallbackIcon)
    {
        var config = Track(ScriptableObject.CreateInstance<GameConfigSO>());
        Set(config, "patientData", Track(new TextAsset(json)));
        Set(config, "catalog", catalog);
        Set(config, "fallbackMedicationIcon", fallbackIcon);
        Set(config, "randomizePatientAssignment", false); // Room 1 is Ann, Room 2 is Ben
        Set(config, "outcomes", TreatmentOutcomeSettings.None());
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
        patient.enabled = false; // the test creates the requests
        go.SetActive(true);
        return patient;
    }

    private MedicalContainer Cabinet(string name, params MedicalItemData[] authored)
    {
        var go = Track(new GameObject(name));
        go.SetActive(false);
        go.AddComponent<NurseInteractable>();
        var cabinet = go.AddComponent<MedicalContainer>();
        Set(cabinet, "containerName", name);
        Set(cabinet, "availableItems", new List<MedicalItemData>(authored));
        go.SetActive(true);
        return cabinet;
    }

    private PatientRoster Roster(GameConfigSO config)
    {
        LogAssert.Expect(LogType.Warning, new Regex("Unknown medication id \"Aspirin\""));
        LogAssert.Expect(LogType.Warning, new Regex("Unknown symptom \"Hiccups\""));
        var go = Track(new GameObject("PatientRoster"));
        go.SetActive(false);
        var roster = go.AddComponent<PatientRoster>();
        Set(roster, "config", config);
        go.SetActive(true);
        return roster;
    }

    private void Open(MedicalContainer cabinet) => cabinet.GetComponent<NurseInteractable>().Interact(nurse);
    private void Use(BasePatient patient) => patient.GetComponent<NurseInteractable>().Interact(nurse);

    [UnityTest]
    public IEnumerator UnknownMedication_IsStocked_ShownTaken_AndTreatsThePatient()
    {
        MedicalContainer pharmacy = Cabinet("Pharmacy", Item("Paracetamol"));
        BasePatient ann = Bed("Room 1");
        BasePatient ben = Bed("Room 2");
        PatientRoster roster = Roster(Config(Json, levelConfig.FallbackMedicationIcon));
        yield return null;

        // One stand-in for "Aspirin"/"aspirin", stocked next to Paracetamol (the only cabinet).
        MedicalItemData aspirin = roster.Inventory.Single(i => i.IsRuntimeFallback);
        Assert.AreEqual("Aspirin", aspirin.itemName);
        Assert.AreEqual(levelConfig.FallbackMedicationIcon, aspirin.icon);
        CollectionAssert.AreEquivalent(new[] { Item("Paracetamol"), aspirin }, pharmacy.AvailableItems);
        Assert.AreEqual("Ann", ann.PatientName);
        Assert.IsTrue(roster.Registry.CanTreat(aspirin, Symptom("Headache")));

        // The menu lists it with its name, an empty description and the symptoms it treats.
        Open(pharmacy);
        yield return null;
        Assert.IsTrue(ui.IsOpen);
        MedicalItemButton entry = ui.VisibleEntries.Single(e => e.ShownName == "Aspirin");
        Assert.AreEqual("", entry.ShownDescription);
        Assert.AreEqual("Treats: Headache, Fever", entry.ShownTreats);
        Assert.AreEqual("Treats: Fever, Hiccups",
            ui.VisibleEntries.Single(e => e.ShownName == "Paracetamol").ShownTreats, "the made-up symptom is listed too");

        // Ann's headache, severity 3: the inspection panel and the monitor show it.
        Assert.IsTrue(ann.GenerateSpecificRequest(Symptom("Headache")));
        Use(ann);
        Assert.AreEqual("Symptom: Headache", inspection.ShownSymptom);
        monitor.Open();
        yield return null;
        Assert.AreEqual("Headache", monitor.VisibleRows.Single().ShownSymptom);
        Use(ann); // close the panel

        // Take it, see it in hand, and treat her.
        entry.Select();
        yield return null;
        Assert.AreEqual(aspirin, carrier.HeldItem);
        Assert.IsFalse(ui.IsOpen);
        Assert.AreEqual("Aspirin", heldView.ShownText);

        Use(ann);
        Assert.IsFalse(ann.HasActiveRequest, "treated by the stand-in");
        Assert.IsFalse(carrier.IsHolding);
        StringAssert.Contains("Ann", confirmation.ShownMessage);

        // The same stand-in treats Ben's fever; the made-up symptom works with a real item.
        Assert.IsTrue(ben.GenerateSpecificRequest(Symptom("Fever")));
        Assert.AreEqual(TreatmentOutcome.Treated, ben.Deliver(aspirin));
        SymptomData hiccups = roster.AdmittedSymptoms.Single(s => s.IsRuntimeFallback);
        Assert.IsTrue(ben.GenerateSpecificRequest(hiccups));
        Assert.AreEqual(TreatmentOutcome.Inspected, ben.Deliver(null));
        Assert.AreEqual(TreatmentOutcome.Treated, ben.Deliver(Item("Paracetamol")));

        Assert.AreEqual(PlayerStats.MaxValue, stats.GetValue(PlayerStats.Stat.DistanceFromDismissal), 1e-4f, "no penalties");
    }

    [UnityTest]
    public IEnumerator UnknownMedication_WithNoFallbackIcon_ShowsWithoutAnIcon()
    {
        MedicalContainer pharmacy = Cabinet("Pharmacy");
        Bed("Room 1");
        PatientRoster roster = Roster(Config(Json, null));
        yield return null;

        MedicalItemData aspirin = roster.Inventory.Single(i => i.IsRuntimeFallback);
        Assert.IsNull(aspirin.icon);
        CollectionAssert.Contains(pharmacy.AvailableItems, aspirin, "goes to the first cabinet when no cabinet lists it");

        Open(pharmacy);
        yield return null;
        ui.VisibleEntries.Single(e => e.ShownName == "Aspirin").Select();
        yield return null;
        Assert.AreEqual("Aspirin", heldView.ShownText);
    }

    [UnityTest]
    public IEnumerator UnknownMedication_IsReleased_WhenTheLevelEnds()
    {
        Cabinet("Pharmacy");
        Bed("Room 1");
        PatientRoster roster = Roster(Config(Json, null));
        MedicalItemData aspirin = roster.Inventory.Single(i => i.IsRuntimeFallback);
        carrier.TryHold(aspirin);

        Object.Destroy(roster.gameObject);
        yield return null;
        yield return null;

        Assert.IsTrue(aspirin == null, "the stand-in is destroyed with the roster");
        Assert.IsTrue(carrier.HeldItem == null, "a carried stand-in is gone too");
    }
}
#endif
