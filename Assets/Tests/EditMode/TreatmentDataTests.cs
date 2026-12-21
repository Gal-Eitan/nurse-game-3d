using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

/// <summary>The project's own treatment data: the catalog and every level's GameConfigSO and patient JSON.</summary>
public class TreatmentDataTests
{
    private const string ProjectCatalogPath = "Assets/Data/TreatmentCatalog.asset";

    private PatientDataTestKit kit;

    [SetUp]
    public void SetUp() => kit = new PatientDataTestKit();

    [TearDown]
    public void TearDown() => kit.Dispose();

    private static TreatmentCatalog LoadProjectCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>(ProjectCatalogPath);
        Assert.IsNotNull(catalog, "Missing " + ProjectCatalogPath);
        return catalog;
    }

    [Test]
    public void ProjectCatalog_IsValid()
    {
        List<string> issues = LoadProjectCatalog().Validate();
        Assert.IsEmpty(issues, string.Join("\n", issues));
    }

    [Test]
    public void ProjectCatalog_ItemsHavePlayerFacingInfo()
    {
        foreach (MedicalItemData item in LoadProjectCatalog().Items)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.itemName), item.name + " name");
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Description), item.name + " description");
            Assert.IsNotNull(item.icon, item.name + " icon");
        }

        foreach (SymptomData symptom in LoadProjectCatalog().Symptoms)
            Assert.IsFalse(string.IsNullOrWhiteSpace(symptom.Description), symptom.name + " description");
    }

    [TestCaseSource(typeof(PatientDataTestKit), nameof(PatientDataTestKit.Levels))]
    public void LevelPatientData_LoadsWithoutProblems(string level)
    {
        GameConfigSO config = PatientDataTestKit.Config(level);
        Assert.AreEqual(LoadProjectCatalog(), config.Catalog, "levels share the project catalog");

        LevelPatientData data = kit.LoadLevel(level);
        Assert.IsEmpty(data.Errors, string.Join("\n", data.Errors));
        Assert.IsEmpty(data.Warnings, string.Join("\n", data.Warnings));
        Assert.IsEmpty(data.RuntimeAssets, "every JSON name has an asset");
        Assert.IsNotEmpty(data.Patients);
        CollectionAssert.AllItemsAreUnique(data.Patients.Select(p => p.PatientName));
    }

    [Test]
    public void AllLevels_AgreeOnWhatTreatsWhat()
    {
        var seen = new Dictionary<SymptomData, (string level, HashSet<MedicalItemData> treatments)>();
        foreach (string level in PatientDataTestKit.Levels)
        {
            TreatmentRegistry registry = kit.LoadLevel(level).Registry;
            foreach (SymptomData symptom in registry.Symptoms)
            {
                var treatments = new HashSet<MedicalItemData>(registry.GetTreatments(symptom));
                if (seen.TryGetValue(symptom, out var first))
                    Assert.IsTrue(first.treatments.SetEquals(treatments), $"{symptom.Id}: {level} disagrees with {first.level}");
                else
                    seen.Add(symptom, (level, treatments));
            }
        }
    }

    [Test]
    public void ProjectData_MatchesDesignExamples()
    {
        TreatmentRegistry registry = kit.LoadLevel("Medium").Registry;
        TreatmentCatalog catalog = LoadProjectCatalog();
        SymptomData Find(string id) => catalog.Symptoms.Single(s => s.Id == id);
        MedicalItemData Named(string n) => catalog.Items.Single(i => i.itemName == n);

        Assert.IsTrue(registry.CanTreat(Named("Paracetamol"), Find("Headache")));
        Assert.IsTrue(registry.CanTreat(Named("Paracetamol"), Find("Fever")));
        Assert.IsTrue(registry.CanTreat(Named("Water"), Find("Dehydration")));
        Assert.IsTrue(registry.CanTreat(Named("IV Bag"), Find("Dehydration")));

        Assert.That(catalog.Items.Any(i => registry.GetTreatableSymptoms(i).Count > 1), "some item should treat several symptoms");
        Assert.That(catalog.Symptoms.Any(s => registry.GetTreatments(s).Count > 1), "some symptom should have several treatments");
    }

    [TestCaseSource(typeof(PatientDataTestKit), nameof(PatientDataTestKit.Levels))]
    public void LevelInventory_TreatsEveryPossibleSymptom(string level)
    {
        LevelPatientData data = kit.LoadLevel(level);
        foreach (PatientProfile patient in data.Patients)
        {
            // What the cabinets get when only this patient is in a bed.
            List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, new[] { patient });
            foreach (PatientSymptom possible in patient.PossibleSymptoms)
                Assert.That(inventory.Any(m => data.Registry.CanTreat(m, possible.Symptom)), $"{patient.PatientName}: {possible.Symptom.Id}");
            foreach (MedicalItemData item in inventory)
                Assert.That(patient.PossibleSymptoms.Any(s => data.Registry.CanTreat(item, s.Symptom)), $"{patient.PatientName}: {item.Id} treats them");
        }
    }
}
