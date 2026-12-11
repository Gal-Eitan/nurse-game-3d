
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMedicalItem",
    menuName = "Hospital/Medical Item"
)]
public class MedicalItemData : ItemData
{
    [SerializeField, TextArea(3, 6)]
    private string description;

    [Tooltip("Symptoms this item treats (fictional gameplay rules). " +
             "A symptom may appear on several items.")]
    [SerializeField]
    private List<SymptomData> treatedSymptoms = new();

    public string Description => description;

    public IReadOnlyList<SymptomData> TreatedSymptoms => treatedSymptoms;

    public bool Treats(SymptomData symptom)
    {
        return symptom != null && treatedSymptoms.Contains(symptom);
    }
}
