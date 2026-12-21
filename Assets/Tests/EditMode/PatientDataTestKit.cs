using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Shared helpers for tests of the patient JSON, the treatment rules and the cabinet inventory.</summary>
public sealed class PatientDataTestKit : IDisposable
{
    public static readonly string[] Levels = { "Tutorial", "Easy", "Medium", "Hard" };

    private readonly List<Object> created = new();
    private readonly List<LevelPatientData> loaded = new();

    public void Dispose()
    {
        foreach (LevelPatientData data in loaded)
            data.ReleaseRuntimeAssets();
        foreach (Object o in created)
            if (o != null) Object.DestroyImmediate(o);
        loaded.Clear();
        created.Clear();
    }

    // ------------------------------------------------------------ project data

    public static GameConfigSO Config(string level)
    {
        string path = $"Assets/Data/Levels/{level}GameConfig.asset";
        var config = AssetDatabase.LoadAssetAtPath<GameConfigSO>(path);
        Assert.IsNotNull(config, "Missing " + path);
        return config;
    }

    /// <summary>Loads a level's patient JSON through its GameConfigSO (runtime assets released on Dispose).</summary>
    public LevelPatientData LoadLevel(string level) => Track(PatientDataLoader.Load(Config(level)));

    public LevelPatientData Load(string json, TreatmentCatalog catalog) => Track(PatientDataLoader.Load(json, catalog));

    /// <summary>
    /// Checks a level scene's PatientRoster points at the level's config and that, if every JSON patient got a
    /// bed, the cabinets it would stock (planned, nothing changed) could treat every symptom they may get.
    /// Any smaller set of admitted patients gets a subset of this. Returns that plan: cabinet -> medications.
    /// </summary>
    public Dictionary<MedicalContainer, List<MedicalItemData>> AssertLevelIsTreatable(Scene scene, string level)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        PatientRoster roster = roots.SelectMany(r => r.GetComponentsInChildren<PatientRoster>(true)).Single();
        Assert.AreEqual(Config(level), roster.Config, "the roster uses this level's GameConfigSO");

        LevelPatientData data = LoadLevel(level);
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients);
        var plan = CabinetInventoryInitializer.Plan(
            roots.SelectMany(r => r.GetComponentsInChildren<MedicalContainer>(true)), inventory);

        List<MedicalItemData> stocked = plan.Values.SelectMany(v => v).ToList();
        foreach (PatientProfile patient in data.Patients)
            foreach (PatientSymptom possible in patient.PossibleSymptoms)
                Assert.That(stocked.Any(m => data.Registry.CanTreat(m, possible.Symptom)),
                    $"{patient.PatientName}: {possible.Symptom.Id} has a treatment in a closet");
        return plan;
    }

    private LevelPatientData Track(LevelPatientData data)
    {
        loaded.Add(data);
        return data;
    }

    // ------------------------------------------------------------ test assets

    public SymptomData Symptom(string id, string displayName = null)
    {
        var s = ScriptableObject.CreateInstance<SymptomData>();
        s.name = id;
        if (displayName != null)
            SetString(s, "displayName", displayName);
        created.Add(s);
        return s;
    }

    public MedicalItemData Item(string id, string itemName = null)
    {
        var item = ScriptableObject.CreateInstance<MedicalItemData>();
        item.name = id;
        item.itemName = itemName ?? id;
        created.Add(item);
        return item;
    }

    public TreatmentCatalog Catalog(IEnumerable<MedicalItemData> items, IEnumerable<SymptomData> symptoms)
    {
        var catalog = ScriptableObject.CreateInstance<TreatmentCatalog>();
        SetList(catalog, "items", items.Cast<Object>().ToArray());
        SetList(catalog, "symptoms", symptoms.Cast<Object>().ToArray());
        created.Add(catalog);
        return catalog;
    }

    public MedicalContainer Cabinet(string name, params MedicalItemData[] items) => Container<MedicalContainer>(name, items);

    public T Container<T>(string name, params MedicalItemData[] items) where T : MedicalContainer
    {
        var go = new GameObject(name);
        created.Add(go);
        var container = go.AddComponent<T>();
        SetList(container, "availableItems", items.Cast<Object>().ToArray());
        return container;
    }

    // ------------------------------------------------------------ JSON

    public static SymptomEntry S(string name, int severity, params string[] treatments) =>
        new SymptomEntry { symptomName = name, severity = severity, treatments = treatments.ToList() };

    public static PatientEntry P(string name, params SymptomEntry[] symptoms) =>
        new PatientEntry { patientName = name, diseaseName = "Test", possibleSymptoms = symptoms.ToList() };

    public static string Json(params PatientEntry[] patients) =>
        JsonUtility.ToJson(new PatientDataFile { patients = patients.ToList() });

    // ------------------------------------------------------------ serialization

    public static void SetList(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty(field);
        Assert.IsNotNull(list, "missing field " + field);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetString(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
