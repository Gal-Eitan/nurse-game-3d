using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Works out a level's fixed cabinet stock once, at level start, and puts it in the cabinets.
/// The stock is every medication that treats any symptom any of the level's patients may present
/// (including patients who never get a bed), plus the configured distractors, without duplicates.
/// It never changes during the level: nothing here listens to patient events.
/// Medical carts are storage, not supply, and are never touched.
/// </summary>
public static class CabinetInventoryInitializer
{
    /// <summary>Required medications for every possible symptom, then the distractors; each once.</summary>
    public static List<MedicalItemData> BuildInventory(
        TreatmentRegistry registry,
        IEnumerable<PatientProfile> eligiblePatients,
        IEnumerable<MedicalItemData> baselineDistractors)
    {
        List<MedicalItemData> inventory = registry != null
            ? registry.GetRequiredMedications(eligiblePatients)
            : new List<MedicalItemData>();

        if (baselineDistractors != null)
        {
            foreach (MedicalItemData distractor in baselineDistractors)
            {
                if (distractor != null && !inventory.Contains(distractor))
                    inventory.Add(distractor);
            }
        }

        return inventory;
    }

    /// <summary>
    /// Stocks the cabinets with exactly the inventory (see Plan) and returns what each cabinet got.
    /// </summary>
    public static Dictionary<MedicalContainer, List<MedicalItemData>> Populate(
        IEnumerable<MedicalContainer> containers,
        IReadOnlyList<MedicalItemData> inventory,
        MedicalContainer defaultCabinet = null)
    {
        Dictionary<MedicalContainer, List<MedicalItemData>> stock = Plan(containers, inventory, defaultCabinet);

        foreach (KeyValuePair<MedicalContainer, List<MedicalItemData>> pair in stock)
            pair.Key.InitializeStock(pair.Value);

        return stock;
    }

    /// <summary>
    /// Which cabinet gets which medication, without changing anything. Each medication stays in the
    /// cabinet(s) the level designer put it in, so split supply rooms keep their roles; a medication no
    /// cabinet lists goes to defaultCabinet (or the first cabinet). Authored items outside the inventory
    /// are left out. Carts are skipped.
    /// </summary>
    public static Dictionary<MedicalContainer, List<MedicalItemData>> Plan(
        IEnumerable<MedicalContainer> containers,
        IReadOnlyList<MedicalItemData> inventory,
        MedicalContainer defaultCabinet = null)
    {
        List<MedicalContainer> cabinets = containers
            .Where(c => c != null && c is not MedicalCart)
            .ToList();

        var stock = new Dictionary<MedicalContainer, List<MedicalItemData>>();
        if (cabinets.Count == 0 || inventory == null)
            return stock;

        var placed = new HashSet<MedicalItemData>();
        foreach (MedicalContainer cabinet in cabinets)
        {
            var items = new List<MedicalItemData>();
            foreach (MedicalItemData item in cabinet.AvailableItems)
            {
                if (item != null && inventory.Contains(item) && !items.Contains(item))
                {
                    items.Add(item);
                    placed.Add(item);
                }
            }

            stock.Add(cabinet, items);
        }

        MedicalContainer fallback = defaultCabinet != null && stock.ContainsKey(defaultCabinet) ? defaultCabinet : cabinets[0];
        foreach (MedicalItemData item in inventory)
        {
            if (item != null && !placed.Contains(item))
            {
                stock[fallback].Add(item);
                placed.Add(item);
            }
        }

        return stock;
    }
}
