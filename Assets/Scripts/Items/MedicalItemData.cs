using UnityEngine;

/// <summary>
/// A medication the nurse can take from a cabinet and deliver. Which symptoms it treats is not stored here:
/// the level's patient JSON defines it (see TreatmentRegistry), matched by Id.
/// </summary>
[CreateAssetMenu(
    fileName = "NewMedicalItem",
    menuName = "Hospital/Medical Item"
)]
public class MedicalItemData : ItemData
{
    [Tooltip("Stable key used by the patient JSON's \"treatments\". Defaults to the asset name.")]
    [SerializeField] private string id;

    [SerializeField, TextArea(3, 6)]
    private string description;

    public string Id => string.IsNullOrEmpty(id) ? name : id;

    public string Description => description;

    /// <summary>True for an item made at runtime because the JSON named a medication with no asset.</summary>
    public bool IsRuntimeFallback { get; private set; }

    /// <summary>Makes a stand-in for a medication the JSON names but no asset provides.</summary>
    internal static MedicalItemData CreateRuntimeFallback(string medicationId, Sprite icon)
    {
        var item = CreateInstance<MedicalItemData>();
        item.name = medicationId;
        item.id = medicationId;
        item.itemName = medicationId;
        item.icon = icon;
        item.description = "";
        item.IsRuntimeFallback = true;
        item.hideFlags = HideFlags.DontSave;
        return item;
    }
}
