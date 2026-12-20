using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The result of loading a level's patient JSON: patients, treatment rules and any data problems.</summary>
public sealed class LevelPatientData
{
    private readonly List<PatientProfile> patients = new();
    private readonly List<string> errors = new();
    private readonly List<string> warnings = new();
    private readonly List<ScriptableObject> runtimeAssets = new();

    public IReadOnlyList<PatientProfile> Patients => patients;
    public TreatmentRegistry Registry { get; } = new TreatmentRegistry();

    /// <summary>Data problems that change what the designer wrote (entries left out, values clamped, conflicts).</summary>
    public IReadOnlyList<string> Errors => errors;

    /// <summary>Problems the loader worked around (runtime stand-ins for missing assets, duplicates ignored).</summary>
    public IReadOnlyList<string> Warnings => warnings;

    /// <summary>Medications and symptoms made at runtime because no asset matched their JSON name.</summary>
    public IReadOnlyList<ScriptableObject> RuntimeAssets => runtimeAssets;

    internal void AddPatient(PatientProfile profile) => patients.Add(profile);
    internal void Error(string message) => errors.Add(message);
    internal void Warn(string message) => warnings.Add(message);
    internal void AddRuntimeAsset(ScriptableObject asset) => runtimeAssets.Add(asset);

    /// <summary>Destroys the runtime stand-ins (call when the level ends).</summary>
    public void ReleaseRuntimeAssets()
    {
        foreach (ScriptableObject asset in runtimeAssets)
        {
            if (asset == null)
                continue;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(asset);
            else
                UnityEngine.Object.DestroyImmediate(asset);
        }

        runtimeAssets.Clear();
    }
}

/// <summary>
/// Reads and validates a level's patient JSON (see PatientDataModels) and resolves its names to the
/// catalog's SymptomData / MedicalItemData assets by stable id. Parses once per call; PatientRoster calls it
/// once per level session. A medication or symptom with no asset gets one runtime stand-in, reused for
/// every mention, so nothing the JSON needs is silently dropped.
/// </summary>
public static class PatientDataLoader
{
    public const int MinSeverity = 1;
    public const int MaxSeverity = 3;

    public static LevelPatientData Load(GameConfigSO config)
    {
        if (config == null)
        {
            var empty = new LevelPatientData();
            empty.Error("No GameConfigSO assigned.");
            return empty;
        }

        if (config.PatientData == null)
        {
            var empty = new LevelPatientData();
            empty.Error($"{config.name}: no patient JSON assigned.");
            return empty;
        }

        return Load(config.PatientData.text, config.Catalog, config.FallbackMedicationIcon);
    }

    public static LevelPatientData Load(string json, TreatmentCatalog catalog, Sprite fallbackMedicationIcon = null)
    {
        var data = new LevelPatientData();

        if (string.IsNullOrWhiteSpace(json))
        {
            data.Error("The patient JSON is empty.");
            return data;
        }

        PatientDataFile file;
        try
        {
            file = JsonUtility.FromJson<PatientDataFile>(json);
        }
        catch (Exception e)
        {
            data.Error("The patient JSON could not be read: " + e.Message);
            return data;
        }

        if (file?.patients == null || file.patients.Count == 0)
        {
            data.Error("The patient JSON has no patients.");
            return data;
        }

        if (catalog == null)
            data.Error("No TreatmentCatalog assigned: every symptom and medication will be a runtime stand-in.");
        else
            foreach (string issue in catalog.Validate())
                data.Error("Catalog: " + issue);

        var resolver = new Resolver(catalog, fallbackMedicationIcon, data);
        var definitions = new Dictionary<SymptomData, (HashSet<MedicalItemData> set, string where)>();
        var patientNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < file.patients.Count; i++)
        {
            PatientEntry entry = file.patients[i];
            if (entry == null)
            {
                data.Error($"Patient #{i + 1} is empty.");
                continue;
            }

            string patientName = entry.patientName?.Trim();
            if (string.IsNullOrEmpty(patientName))
            {
                patientName = $"Patient {i + 1}";
                data.Error($"Patient #{i + 1} has no patientName (shown as \"{patientName}\").");
            }
            else if (!patientNames.Add(patientName))
            {
                data.Warn($"Patient name \"{patientName}\" is used more than once.");
            }

            if (entry.possibleSymptoms == null || entry.possibleSymptoms.Count == 0)
            {
                data.Error($"{patientName} has no possibleSymptoms and was left out.");
                continue;
            }

            var symptoms = new List<PatientSymptom>();
            var seenInPatient = new HashSet<SymptomData>();

            for (int j = 0; j < entry.possibleSymptoms.Count; j++)
            {
                SymptomEntry symptomEntry = entry.possibleSymptoms[j];
                string where = $"{patientName}, symptom #{j + 1}";

                if (symptomEntry == null || string.IsNullOrWhiteSpace(symptomEntry.symptomName))
                {
                    data.Error($"{where} has no symptomName and was left out.");
                    continue;
                }

                SymptomData symptom = resolver.Symptom(symptomEntry.symptomName);
                where = $"{patientName}, {symptom.DisplayName}";

                if (!seenInPatient.Add(symptom))
                {
                    data.Warn($"{where} is listed twice; the first entry is used.");
                    continue;
                }

                int severity = symptomEntry.severity;
                if (severity < MinSeverity || severity > MaxSeverity)
                {
                    int clamped = Mathf.Clamp(severity, MinSeverity, MaxSeverity);
                    data.Error($"{where}: severity {severity} is outside {MinSeverity}-{MaxSeverity} (using {clamped}).");
                    severity = clamped;
                }

                if (symptomEntry.treatments == null || symptomEntry.treatments.Count == 0)
                {
                    data.Error($"{where} has no treatments and was left out (it could never be treated).");
                    seenInPatient.Remove(symptom);
                    continue;
                }

                var treatments = new List<MedicalItemData>();
                foreach (string treatment in symptomEntry.treatments)
                {
                    if (string.IsNullOrWhiteSpace(treatment))
                    {
                        data.Error($"{where} has an empty treatment name.");
                        continue;
                    }

                    MedicalItemData medication = resolver.Medication(treatment);
                    if (treatments.Contains(medication))
                        data.Warn($"{where} lists {medication.Id} twice.");
                    else
                        treatments.Add(medication);
                }

                if (treatments.Count == 0)
                {
                    data.Error($"{where} has no valid treatments and was left out (it could never be treated).");
                    seenInPatient.Remove(symptom);
                    continue;
                }

                if (definitions.TryGetValue(symptom, out var defined))
                {
                    if (!defined.set.SetEquals(treatments))
                    {
                        data.Error($"Conflicting treatments for {symptom.DisplayName}: {where} lists " +
                                   $"[{Names(treatments)}] but {defined.where} lists [{Names(defined.set)}]. The first is used.");
                    }
                }
                else
                {
                    data.Registry.Define(symptom, treatments);
                    definitions.Add(symptom, (new HashSet<MedicalItemData>(treatments), patientName));
                }

                symptoms.Add(new PatientSymptom(symptom, severity));
            }

            if (symptoms.Count == 0)
            {
                data.Error($"{patientName} has no valid symptoms and was left out.");
                continue;
            }

            data.AddPatient(new PatientProfile(patientName, entry.diseaseName?.Trim() ?? "", symptoms));
        }

        if (catalog != null)
        {
            data.Registry.SortSymptomLists((a, b) =>
            {
                int order = catalog.SymptomOrder(a).CompareTo(catalog.SymptomOrder(b));
                return order != 0 ? order : string.CompareOrdinal(a.DisplayName, b.DisplayName);
            });
        }

        return data;
    }

    private static string Names(IEnumerable<MedicalItemData> medications) =>
        string.Join(", ", medications.Select(m => m.Id).OrderBy(n => n, StringComparer.Ordinal));

    /// <summary>Name -> asset lookups for one load, with one runtime stand-in per unknown name.</summary>
    private sealed class Resolver
    {
        private readonly TreatmentCatalog catalog;
        private readonly Sprite fallbackIcon;
        private readonly LevelPatientData data;
        private readonly Dictionary<string, MedicalItemData> medications = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SymptomData> symptoms = new(StringComparer.OrdinalIgnoreCase);

        public Resolver(TreatmentCatalog catalog, Sprite fallbackIcon, LevelPatientData data)
        {
            this.catalog = catalog;
            this.fallbackIcon = fallbackIcon;
            this.data = data;
        }

        public MedicalItemData Medication(string key)
        {
            key = key.Trim();
            if (medications.TryGetValue(key, out MedicalItemData known))
                return known;

            MedicalItemData medication = catalog != null ? catalog.FindItem(key) : null;
            if (medication == null)
            {
                medication = MedicalItemData.CreateRuntimeFallback(key, fallbackIcon);
                data.AddRuntimeAsset(medication);
                data.Warn($"Unknown medication id \"{key}\": no MedicalItemData asset in the catalog, so a runtime item was made for it.");
            }

            medications.Add(key, medication);
            return medication;
        }

        public SymptomData Symptom(string key)
        {
            key = key.Trim();
            if (symptoms.TryGetValue(key, out SymptomData known))
                return known;

            SymptomData symptom = catalog != null ? catalog.FindSymptom(key) : null;
            if (symptom == null)
            {
                symptom = SymptomData.CreateRuntimeFallback(key);
                data.AddRuntimeAsset(symptom);
                data.Warn($"Unknown symptom \"{key}\": no SymptomData asset in the catalog, so a runtime symptom was made for it.");
            }

            symptoms.Add(key, symptom);
            return symptom;
        }
    }
}
