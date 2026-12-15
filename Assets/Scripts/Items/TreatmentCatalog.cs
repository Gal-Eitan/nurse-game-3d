using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The set of symptoms and medical items available to a level, plus the reverse
/// lookup (symptom -> valid treatments). Relationships themselves live on
/// MedicalItemData, so adding an item or symptom never requires code changes.
/// </summary>
[CreateAssetMenu(fileName = "TreatmentCatalog", menuName = "Hospital/Treatment Catalog")]
public class TreatmentCatalog : ScriptableObject
{
    [SerializeField] private List<MedicalItemData> items = new();
    [SerializeField] private List<SymptomData> symptoms = new();

    public IReadOnlyList<MedicalItemData> Items => items;
    public IReadOnlyList<SymptomData> Symptoms => symptoms;

    /// <summary>Adds every catalog item that treats the symptom to results (results is cleared first).</summary>
    public void GetTreatmentsFor(SymptomData symptom, List<MedicalItemData> results)
    {
        results.Clear();

        if (symptom == null)
            return;

        foreach (MedicalItemData item in items)
        {
            if (item != null && item.Treats(symptom))
                results.Add(item);
        }
    }

    public List<MedicalItemData> GetTreatmentsFor(SymptomData symptom)
    {
        var results = new List<MedicalItemData>();
        GetTreatmentsFor(symptom, results);
        return results;
    }

    /// <summary>Returns human-readable data problems. Empty means the catalog is consistent.</summary>
    public List<string> Validate()
    {
        var issues = new List<string>();
        var seenIds = new HashSet<string>();
        var seenSymptoms = new HashSet<SymptomData>();
        var seenItems = new HashSet<MedicalItemData>();

        foreach (SymptomData symptom in symptoms)
        {
            if (symptom == null) { issues.Add("Symptom list contains an empty entry."); continue; }
            if (!seenSymptoms.Add(symptom)) issues.Add($"Symptom '{symptom.name}' is listed twice.");
            if (!seenIds.Add(symptom.Id)) issues.Add($"Symptom id '{symptom.Id}' is used by more than one symptom.");
            if (GetTreatmentsFor(symptom).Count == 0) issues.Add($"Symptom '{symptom.DisplayName}' has no treatment in this catalog.");
        }

        foreach (MedicalItemData item in items)
        {
            if (item == null) { issues.Add("Item list contains an empty entry."); continue; }
            if (!seenItems.Add(item)) issues.Add($"Item '{item.name}' is listed twice.");
            if (string.IsNullOrEmpty(item.itemName)) issues.Add($"Item '{item.name}' has no itemName.");
            if (item.TreatedSymptoms.Count == 0) issues.Add($"Item '{item.itemName}' treats no symptoms.");

            foreach (SymptomData treated in item.TreatedSymptoms)
            {
                if (treated == null) issues.Add($"Item '{item.itemName}' has an empty symptom entry.");
                else if (!symptoms.Contains(treated)) issues.Add($"Item '{item.itemName}' treats '{treated.DisplayName}', which is not in this catalog.");
            }
        }

        return issues;
    }
}
