using UnityEngine;

/// <summary>
/// A symptom a patient can present with. Which medications treat it comes from the level's patient JSON
/// (see TreatmentRegistry), matched by Id. Fictional gameplay rules only.
/// </summary>
[CreateAssetMenu(fileName = "NewSymptom", menuName = "Hospital/Symptom")]
public class SymptomData : ScriptableObject
{
    [Tooltip("Stable key for the patient JSON, save data and live-ops configs. Defaults to the asset name.")]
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

    /// <summary>True for a symptom made at runtime because the JSON named a symptom with no asset.</summary>
    public bool IsRuntimeFallback { get; private set; }

    /// <summary>Makes a stand-in for a symptom the JSON names but no asset provides.</summary>
    internal static SymptomData CreateRuntimeFallback(string symptomName)
    {
        var symptom = CreateInstance<SymptomData>();
        symptom.name = symptomName;
        symptom.id = symptomName;
        symptom.displayName = symptomName;
        symptom.description = "";
        symptom.IsRuntimeFallback = true;
        symptom.hideFlags = HideFlags.DontSave;
        return symptom;
    }
}
