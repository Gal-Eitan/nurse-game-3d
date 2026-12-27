using UnityEngine;

/// <summary>
/// Medical items cross the network as stable ids (MedicalItemData.Id), never as object references: each
/// game instance resolves an id to its own copy from the level's stock (PatientRoster.Inventory), which also
/// covers runtime items made from the patient JSON.
/// </summary>
public static class CoopItems
{
    private static PatientRoster roster;

    public static string Id(ItemData item) =>
        item is MedicalItemData medical ? medical.Id : item != null ? item.itemName : "";

    public static ItemData Find(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        if (roster == null)
            roster = Object.FindAnyObjectByType<PatientRoster>();
        if (roster == null)
            return null;

        foreach (MedicalItemData item in roster.Inventory)
            if (item != null && string.Equals(item.Id, id, System.StringComparison.OrdinalIgnoreCase))
                return item;
        return null;
    }

    /// <summary>The local player's nurse carrier (each game instance has exactly one nurse).</summary>
    public static NurseItemCarrier LocalCarrier() => Object.FindAnyObjectByType<NurseItemCarrier>();
}
