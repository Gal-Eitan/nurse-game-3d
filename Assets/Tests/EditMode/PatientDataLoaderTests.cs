using System.Linq;
using NUnit.Framework;
using static PatientDataTestKit;

/// <summary>Reading and validating the patient JSON (PatientDataLoader).</summary>
public class PatientDataLoaderTests
{
    private PatientDataTestKit kit;
    private SymptomData headache, fever, musclePain;
    private MedicalItemData paracetamol, ibuprofen;
    private TreatmentCatalog catalog;

    [SetUp]
    public void SetUp()
    {
        kit = new PatientDataTestKit();
        headache = kit.Symptom("Headache");
        fever = kit.Symptom("Fever");
        musclePain = kit.Symptom("MusclePain", "Muscle Pain");
        paracetamol = kit.Item("Paracetamol");
        ibuprofen = kit.Item("Ibuprofen");
        catalog = kit.Catalog(new[] { paracetamol, ibuprofen }, new[] { headache, fever, musclePain });
    }

    [TearDown]
    public void TearDown() => kit.Dispose();

    [Test]
    public void SchemaExample_Deserializes()
    {
        const string json = @"{
  ""patients"": [
    { ""patientName"": ""Patient A"", ""diseaseName"": ""Example Disease"",
      ""possibleSymptoms"": [
        { ""symptomName"": ""Headache"", ""severity"": 1, ""treatments"": [ ""Paracetamol"", ""Ibuprofen"" ] },
        { ""symptomName"": ""Fever"", ""severity"": 2, ""treatments"": [ ""Paracetamol"", ""Ibuprofen"" ] } ] },
    { ""patientName"": ""Patient B"", ""diseaseName"": ""Example Disease"",
      ""possibleSymptoms"": [
        { ""symptomName"": ""Muscle Pain"", ""severity"": 2, ""treatments"": [ ""Ibuprofen"" ] } ] }
  ]
}";
        LevelPatientData data = kit.Load(json, catalog);

        Assert.IsEmpty(data.Errors, string.Join("\n", data.Errors));
        Assert.IsEmpty(data.Warnings, string.Join("\n", data.Warnings));
        Assert.AreEqual(2, data.Patients.Count);

        PatientProfile a = data.Patients[0];
        Assert.AreEqual("Patient A", a.PatientName);
        Assert.AreEqual("Example Disease", a.DiseaseName);
        Assert.AreEqual(headache, a.PossibleSymptoms[0].Symptom);
        Assert.AreEqual(1, a.PossibleSymptoms[0].Severity);
        Assert.AreEqual(2, a.PossibleSymptoms[1].Severity);
        Assert.AreEqual(musclePain, data.Patients[1].PossibleSymptoms[0].Symptom, "matched by display name");
        Assert.IsEmpty(data.RuntimeAssets, "every name resolved to an existing asset");
    }

    [Test]
    public void NamesResolveToAssets_ById_IgnoringCase()
    {
        LevelPatientData data = kit.Load(Json(P("A", S("headache", 1, "PARACETAMOL"))), catalog);

        Assert.IsEmpty(data.Errors);
        Assert.AreEqual(headache, data.Patients[0].PossibleSymptoms[0].Symptom);
        Assert.IsTrue(data.Registry.CanTreat(paracetamol, headache));
    }

    [TestCase(0)]
    [TestCase(4)]
    [TestCase(-1)]
    public void SeverityOutsideOneToThree_IsReported_AndClamped(int severity)
    {
        LevelPatientData data = kit.Load(Json(P("A", S("Headache", severity, "Paracetamol"))), catalog);

        Assert.That(data.Errors.Any(e => e.Contains("severity") && e.Contains(severity.ToString())), string.Join("\n", data.Errors));
        Assert.AreEqual(severity < 1 ? 1 : 3, data.Patients[0].PossibleSymptoms[0].Severity);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void SeverityOneToThree_IsAccepted(int severity)
    {
        LevelPatientData data = kit.Load(Json(P("A", S("Headache", severity, "Paracetamol"))), catalog);

        Assert.IsEmpty(data.Errors);
        Assert.AreEqual(severity, data.Patients[0].PossibleSymptoms[0].Severity);
    }

    [Test]
    public void SymptomWithNoTreatments_IsReported_AndLeftOut()
    {
        LevelPatientData data = kit.Load(Json(P("A", S("Headache", 1), S("Fever", 2, "Paracetamol"))), catalog);

        Assert.That(data.Errors.Any(e => e.Contains("Headache") && e.Contains("no treatments")), string.Join("\n", data.Errors));
        Assert.AreEqual(new[] { fever }, data.Patients[0].PossibleSymptoms.Select(s => s.Symptom).ToArray());
        Assert.IsFalse(data.Registry.IsDefined(headache));
    }

    [Test]
    public void UnknownMedication_IsReported_AndGetsOneRuntimeItem_ReusedEverywhere()
    {
        LevelPatientData data = kit.Load(Json(
            P("A", S("Headache", 1, "Aspirin")),
            P("B", S("Fever", 2, "aspirin", "Paracetamol"))), catalog);

        Assert.That(data.Warnings.Any(w => w.Contains("Unknown medication") && w.Contains("Aspirin")), string.Join("\n", data.Warnings));
        MedicalItemData aspirin = data.Registry.GetTreatments(headache).Single();
        Assert.IsTrue(aspirin.IsRuntimeFallback);
        Assert.AreEqual("Aspirin", aspirin.itemName);
        Assert.AreEqual("Aspirin", aspirin.Id);
        Assert.IsTrue(data.Registry.CanTreat(aspirin, fever), "the same runtime item treats Fever too");
        Assert.AreEqual(1, data.RuntimeAssets.OfType<MedicalItemData>().Count(), "no duplicate runtime items");
    }

    [Test]
    public void UnknownSymptom_IsReported_AndGetsARuntimeSymptom()
    {
        LevelPatientData data = kit.Load(Json(P("A", S("Nausea", 1, "Paracetamol"))), catalog);

        Assert.That(data.Warnings.Any(w => w.Contains("Unknown symptom") && w.Contains("Nausea")));
        SymptomData nausea = data.Patients[0].PossibleSymptoms[0].Symptom;
        Assert.IsTrue(nausea.IsRuntimeFallback);
        Assert.IsTrue(data.Registry.CanTreat(paracetamol, nausea));
    }

    [Test]
    public void DuplicateMedicationIds_InTheCatalog_AreReported()
    {
        MedicalItemData copy = kit.Item("Paracetamol", "Paracetamol copy");
        TreatmentCatalog duplicated = kit.Catalog(new[] { paracetamol, copy }, new[] { headache });

        LevelPatientData data = kit.Load(Json(P("A", S("Headache", 1, "Paracetamol"))), duplicated);

        Assert.That(data.Errors.Any(e => e.Contains("Duplicate medication id") && e.Contains("Paracetamol")), string.Join("\n", data.Errors));
    }

    [Test]
    public void DuplicateTreatmentInOneSymptom_IsReported_AndCountedOnce()
    {
        LevelPatientData data = kit.Load(Json(P("A", S("Headache", 1, "Paracetamol", "Paracetamol"))), catalog);

        Assert.That(data.Warnings.Any(w => w.Contains("twice")));
        Assert.AreEqual(1, data.Registry.GetTreatments(headache).Count);
    }

    [Test]
    public void ConflictingDefinitions_AreReported_FirstOneWins()
    {
        LevelPatientData data = kit.Load(Json(
            P("A", S("Headache", 1, "Paracetamol")),
            P("B", S("Headache", 2, "Ibuprofen"))), catalog);

        Assert.That(data.Errors.Any(e => e.Contains("Conflicting treatments for Headache")), string.Join("\n", data.Errors));
        Assert.IsTrue(data.Registry.CanTreat(paracetamol, headache));
        Assert.IsFalse(data.Registry.CanTreat(ibuprofen, headache));
        Assert.AreEqual(2, data.Patients[1].PossibleSymptoms[0].Severity, "severity is per patient, not a conflict");
    }

    [Test]
    public void SameDefinitionInSeveralPatients_IsNotAConflict()
    {
        LevelPatientData data = kit.Load(Json(
            P("A", S("Headache", 1, "Paracetamol", "Ibuprofen")),
            P("B", S("Headache", 3, "Ibuprofen", "Paracetamol"))), catalog);

        Assert.IsEmpty(data.Errors, string.Join("\n", data.Errors));
    }

    [Test]
    public void MissingOrInvalidPatientData_IsReported()
    {
        Assert.That(kit.Load("", catalog).Errors.Single(), Does.Contain("empty"));
        Assert.That(kit.Load("{ not json", catalog).Errors.Single(), Does.Contain("could not be read").Or.Contain("no patients"));
        Assert.That(kit.Load(@"{ ""patients"": [] }", catalog).Errors.Single(), Does.Contain("no patients"));

        LevelPatientData data = kit.Load(Json(
            P("", S("Headache", 1, "Paracetamol")),
            P("No symptoms")), catalog);
        Assert.That(data.Errors.Any(e => e.Contains("no patientName")));
        Assert.That(data.Errors.Any(e => e.Contains("No symptoms") && e.Contains("left out")));
        Assert.AreEqual(1, data.Patients.Count, "the nameless patient is kept under a placeholder name");
    }

    [Test]
    public void NoConfig_IsReported()
    {
        Assert.That(PatientDataLoader.Load((GameConfigSO)null).Errors.Single(), Does.Contain("No GameConfigSO"));
    }
}
