using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The symptom and medication assets the patient JSON can refer to, looked up by stable id.
/// Which medication treats which symptom is defined by the JSON (see TreatmentRegistry), not here.
/// </summary>
[CreateAssetMenu(fileName = "TreatmentCatalog", menuName = "Hospital/Treatment Catalog")]
public class TreatmentCatalog : ScriptableObject
{
    [SerializeField] private List<MedicalItemData> items = new();
    [SerializeField] private List<SymptomData> symptoms = new();

    public IReadOnlyList<MedicalItemData> Items => items;
    public IReadOnlyList<SymptomData> Symptoms => symptoms;

    /// <summary>The medication with this id (or, failing that, this item name), ignoring case. Null if none.</summary>
    public MedicalItemData FindItem(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        key = key.Trim();
        foreach (MedicalItemData item in items)
            if (item != null && string.Equals(item.Id, key, StringComparison.OrdinalIgnoreCase))
                return item;

        foreach (MedicalItemData item in items)
            if (item != null && string.Equals(item.itemName, key, StringComparison.OrdinalIgnoreCase))
                return item;

        return null;
    }

    /// <summary>The symptom with this id (or, failing that, this display name), ignoring case. Null if none.</summary>
    public SymptomData FindSymptom(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        key = key.Trim();
        foreach (SymptomData symptom in symptoms)
            if (symptom != null && string.Equals(symptom.Id, key, StringComparison.OrdinalIgnoreCase))
                return symptom;

        foreach (SymptomData symptom in symptoms)
            if (symptom != null && string.Equals(symptom.DisplayName, key, StringComparison.OrdinalIgnoreCase))
                return symptom;

        return null;
    }

    /// <summary>Index in the symptom list (for ordering), or int.MaxValue if not listed.</summary>
    public int SymptomOrder(SymptomData symptom)
    {
        int i = symptoms.IndexOf(symptom);
        return i < 0 ? int.MaxValue : i;
    }

    /// <summary>Returns human-readable data problems. Empty means the catalog is consistent.</summary>
    public List<string> Validate()
    {
        var issues = new List<string>();
        var seenSymptomIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSymptoms = new HashSet<SymptomData>();
        var seenItems = new HashSet<MedicalItemData>();

        foreach (SymptomData symptom in symptoms)
        {
            if (symptom == null) { issues.Add("Symptom list contains an empty entry."); continue; }
            if (!seenSymptoms.Add(symptom)) issues.Add($"Symptom '{symptom.name}' is listed twice.");
            else if (!seenSymptomIds.Add(symptom.Id)) issues.Add($"Symptom id '{symptom.Id}' is used by more than one symptom.");
        }

        foreach (MedicalItemData item in items)
        {
            if (item == null) { issues.Add("Item list contains an empty entry."); continue; }
            if (!seenItems.Add(item)) issues.Add($"Item '{item.name}' is listed twice.");
            else if (!seenItemIds.Add(item.Id)) issues.Add($"Duplicate medication id '{item.Id}'.");
            if (string.IsNullOrEmpty(item.itemName)) issues.Add($"Item '{item.name}' has no itemName.");
        }

        return issues;
    }
}
