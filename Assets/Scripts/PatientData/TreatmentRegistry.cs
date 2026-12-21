using System;
using System.Collections.Generic;

/// <summary>
/// Which medications treat which symptoms (many-to-many), built once from the level's patient JSON.
/// The JSON's symptom -> treatments lists are the only source; the reverse lookup
/// (medication -> symptoms) is derived from them, so the two directions can never disagree.
/// Keys are asset references (resolved from stable ids when the JSON is loaded), never display names.
/// </summary>
public sealed class TreatmentRegistry
{
    private static readonly IReadOnlyList<MedicalItemData> NoMedications = Array.Empty<MedicalItemData>();
    private static readonly IReadOnlyList<SymptomData> NoSymptoms = Array.Empty<SymptomData>();

    private readonly Dictionary<SymptomData, List<MedicalItemData>> treatmentsBySymptom = new();
    private readonly Dictionary<MedicalItemData, List<SymptomData>> symptomsByMedication = new();
    private readonly List<SymptomData> symptoms = new();
    private readonly List<MedicalItemData> medications = new();

    public IReadOnlyList<SymptomData> Symptoms => symptoms;
    public IReadOnlyList<MedicalItemData> Medications => medications;

    /// <summary>
    /// Sets the treatments of a symptom. False (and nothing changes) if the symptom is already defined:
    /// the first definition wins and the loader reports the conflict.
    /// </summary>
    internal bool Define(SymptomData symptom, IEnumerable<MedicalItemData> treatments)
    {
        if (symptom == null || treatmentsBySymptom.ContainsKey(symptom))
            return false;

        var list = new List<MedicalItemData>();
        foreach (MedicalItemData medication in treatments)
        {
            if (medication == null || list.Contains(medication))
                continue;

            list.Add(medication);

            if (!symptomsByMedication.TryGetValue(medication, out List<SymptomData> treated))
            {
                treated = new List<SymptomData>();
                symptomsByMedication.Add(medication, treated);
                medications.Add(medication);
            }

            treated.Add(symptom);
        }

        treatmentsBySymptom.Add(symptom, list);
        symptoms.Add(symptom);
        return true;
    }

    /// <summary>Orders each medication's symptom list (for stable "Treats:" lines).</summary>
    internal void SortSymptomLists(Comparison<SymptomData> comparison)
    {
        foreach (List<SymptomData> list in symptomsByMedication.Values)
            list.Sort(comparison);
    }

    public bool IsDefined(SymptomData symptom) => symptom != null && treatmentsBySymptom.ContainsKey(symptom);

    /// <summary>Every medication that treats the symptom (empty if none or unknown).</summary>
    public IReadOnlyList<MedicalItemData> GetTreatments(SymptomData symptom)
    {
        return symptom != null && treatmentsBySymptom.TryGetValue(symptom, out List<MedicalItemData> list)
            ? list
            : NoMedications;
    }

    /// <summary>Every symptom the medication treats (empty if none or unknown).</summary>
    public IReadOnlyList<SymptomData> GetTreatableSymptoms(MedicalItemData medication)
    {
        return medication != null && symptomsByMedication.TryGetValue(medication, out List<SymptomData> list)
            ? list
            : NoSymptoms;
    }

    /// <summary>True when the item is a medication listed as a treatment for the symptom.</summary>
    public bool CanTreat(ItemData item, SymptomData symptom)
    {
        return item is MedicalItemData medication &&
               symptom != null &&
               treatmentsBySymptom.TryGetValue(symptom, out List<MedicalItemData> list) &&
               list.Contains(medication);
    }

    /// <summary>The unique medications that can treat any symptom any of these patients may present.</summary>
    public List<MedicalItemData> GetRequiredMedications(IEnumerable<PatientProfile> patients)
    {
        var result = new List<MedicalItemData>();
        var seen = new HashSet<MedicalItemData>();

        if (patients == null)
            return result;

        foreach (PatientProfile patient in patients)
        {
            if (patient == null)
                continue;

            foreach (PatientSymptom possible in patient.PossibleSymptoms)
            {
                foreach (MedicalItemData medication in GetTreatments(possible.Symptom))
                {
                    if (seen.Add(medication))
                        result.Add(medication);
                }
            }
        }

        return result;
    }
}
