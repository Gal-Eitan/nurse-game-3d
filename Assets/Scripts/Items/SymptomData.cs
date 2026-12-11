using UnityEngine;

/// <summary>
/// A symptom a patient can present with. Which items treat it is defined on
/// MedicalItemData.treatedSymptoms (the single source of truth); use
/// TreatmentCatalog for the reverse lookup. Fictional gameplay rules only.
/// </summary>
[CreateAssetMenu(fileName = "NewSymptom", menuName = "Hospital/Symptom")]
public class SymptomData : ScriptableObject
{
    [Tooltip("Stable key for save data and live-ops configs. Defaults to the asset name.")]
    [SerializeField] private string id;

    [SerializeField] private string displayName;

    [Tooltip("What the patient tells the nurse. Shown to the player; must not name the treatment.")]
    [SerializeField, TextArea(2, 4)] private string description;

    [Tooltip("Optional. UI falls back to text when empty.")]
    [SerializeField] private Sprite icon;

    public string Id => string.IsNullOrEmpty(id) ? name : id;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public string Description => description;
    public Sprite Icon => icon;

    /// <summary>True when the delivered item is a medical item that lists this symptom.</summary>
    public bool IsTreatedBy(ItemData item)
    {
        return item is MedicalItemData medical && medical.Treats(this);
    }
}
