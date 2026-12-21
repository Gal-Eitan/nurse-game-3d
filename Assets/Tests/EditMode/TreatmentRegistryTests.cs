using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using static PatientDataTestKit;

/// <summary>The many-to-many treatment rules built from the JSON (TreatmentRegistry).</summary>
public class TreatmentRegistryTests
{
    private PatientDataTestKit kit;
    private SymptomData headache, fever, musclePain, nausea;
    private MedicalItemData medA, medB, medC;
    private TreatmentRegistry registry;
    private LevelPatientData data;

    [SetUp]
    public void SetUp()
    {
        kit = new PatientDataTestKit();
        headache = kit.Symptom("Headache");
        fever = kit.Symptom("Fever");
        musclePain = kit.Symptom("MusclePain", "Muscle Pain");
        nausea = kit.Symptom("Nausea");
        medA = kit.Item("MedA");
        medB = kit.Item("MedB");
        medC = kit.Item("MedC");
        TreatmentCatalog catalog = kit.Catalog(new[] { medA, medB, medC }, new[] { headache, fever, musclePain, nausea });

        // Medication A treats Headache and Fever; B treats Headache, Fever and Muscle Pain; C treats Nausea.
        data = kit.Load(Json(
            P("Patient 1", S("Headache", 1, "MedA", "MedB"), S("Fever", 2, "MedA", "MedB")),
            P("Patient 2", S("MusclePain", 2, "MedB")),
            P("Patient 3", S("Nausea", 3, "MedC"))), catalog);
        Assert.IsEmpty(data.Errors, string.Join("\n", data.Errors));
        registry = data.Registry;
    }

    [TearDown]
    public void TearDown() => kit.Dispose();

    [Test]
    public void SymptomWithSeveralMedications_ListsThemAll()
    {
        CollectionAssert.AreEquivalent(new[] { medA, medB }, registry.GetTreatments(headache));
        CollectionAssert.AreEquivalent(new[] { medB }, registry.GetTreatments(musclePain));
    }

    [Test]
    public void MedicationTreatingSeveralSymptoms_ListsThemAll_InCatalogOrder()
    {
        CollectionAssert.AreEqual(new[] { headache, fever }, registry.GetTreatableSymptoms(medA));
        CollectionAssert.AreEqual(new[] { headache, fever, musclePain }, registry.GetTreatableSymptoms(medB));
        CollectionAssert.AreEqual(new[] { nausea }, registry.GetTreatableSymptoms(medC));
    }

    [Test]
    public void BothDirectionsAgree()
    {
        foreach (SymptomData symptom in registry.Symptoms)
            foreach (MedicalItemData medication in registry.GetTreatments(symptom))
                CollectionAssert.Contains(registry.GetTreatableSymptoms(medication), symptom);

        foreach (MedicalItemData medication in registry.Medications)
            foreach (SymptomData symptom in registry.GetTreatableSymptoms(medication))
                CollectionAssert.Contains(registry.GetTreatments(symptom), medication);
    }

    [Test]
    public void CorrectTreatment_IsAccepted_ForEveryValidMedication()
    {
        Assert.IsTrue(registry.CanTreat(medA, headache));
        Assert.IsTrue(registry.CanTreat(medB, headache));
        Assert.IsTrue(registry.CanTreat(medB, musclePain));
        Assert.IsTrue(registry.CanTreat(medC, nausea));
    }

    [Test]
    public void IncorrectTreatment_IsRejected()
    {
        Assert.IsFalse(registry.CanTreat(medA, musclePain));
        Assert.IsFalse(registry.CanTreat(medC, headache));
        Assert.IsFalse(registry.CanTreat(null, headache));
        Assert.IsFalse(registry.CanTreat(medA, null));

        var plainItem = ScriptableObject.CreateInstance<ItemData>();
        try { Assert.IsFalse(registry.CanTreat(plainItem, headache), "a plain ItemData treats nothing"); }
        finally { Object.DestroyImmediate(plainItem); }
    }

    [Test]
    public void UnknownSymptomOrMedication_GivesEmptyLists()
    {
        SymptomData other = kit.Symptom("Other");
        Assert.IsEmpty(registry.GetTreatments(other));
        Assert.IsEmpty(registry.GetTreatableSymptoms(kit.Item("Other")));
        Assert.IsEmpty(registry.GetTreatments(null));
    }

    [Test]
    public void RequiredMedications_AreUnique_AndCoverEveryPossibleSymptom()
    {
        var required = registry.GetRequiredMedications(data.Patients);
        CollectionAssert.AreEquivalent(new[] { medA, medB, medC }, required);
        CollectionAssert.AllItemsAreUnique(required);

        var onlyFirst = registry.GetRequiredMedications(data.Patients.Take(1));
        CollectionAssert.AreEquivalent(new[] { medA, medB }, onlyFirst);
    }

    [Test]
    public void TreatsLine_ComesFromTheRegistry()
    {
        Assert.AreEqual("Treats: Headache, Fever, Muscle Pain", MedicalItemText.TreatsLine(medB, registry));
        Assert.AreEqual("Treats: nothing", MedicalItemText.TreatsLine(kit.Item("Unused"), registry));
        Assert.AreEqual("Treats: nothing", MedicalItemText.TreatsLine(null, registry));
        Assert.AreEqual("Treats: nothing", MedicalItemText.TreatsLine(medA, null));
    }

    [Test]
    public void TreatsLine_NamesOnlyTheGivenSymptoms_WhenLimited()
    {
        // Only Patient 2 (Muscle Pain) is in a bed.
        var admitted = new HashSet<SymptomData> { musclePain };
        Assert.AreEqual("Treats: Muscle Pain", MedicalItemText.TreatsLine(medB, registry, admitted));
        Assert.AreEqual("Treats: nothing", MedicalItemText.TreatsLine(medA, registry, admitted));
        Assert.AreEqual("Treats: Headache, Fever", MedicalItemText.TreatsLine(medA, registry, null), "null: no limit");
    }

    [Test]
    public void SeverityLine_NamesTheLevel()
    {
        Assert.AreEqual("Severity: 1 — Mild", MedicalItemText.SeverityLine(1));
        Assert.AreEqual("Severity: 2 — Moderate", MedicalItemText.SeverityLine(2));
        Assert.AreEqual("Severity: 3 — Severe", MedicalItemText.SeverityLine(3));
    }
}
