using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Works out a level's cabinet stock at level start and puts it in the cabinets. The stock is exactly the
/// medications that treat a symptom one of the level's admitted patients may present, without duplicates:
/// nothing that treats no one is stocked. Treatments, deaths and expiries never change it; only a patient
/// admitted later adds the medications they need (PatientRoster).
/// Medical carts are storage, not supply, and are never touched.
/// </summary>
public static class CabinetInventoryInitializer
{
    /// <summary>Every medication that treats any possible symptom of these patients, each once.</summary>
    public static List<MedicalItemData> BuildInventory(TreatmentRegistry registry, IEnumerable<PatientProfile> patients) =>
        registry != null ? registry.GetRequiredMedications(patients) : new List<MedicalItemData>();

    /// <summary>What each cabinet lists in the scene, before any stocking. Carts are skipped.</summary>
    public static Dictionary<MedicalContainer, List<MedicalItemData>> AuthoredLayout(IEnumerable<MedicalContainer> containers) =>
        containers
            .Where(c => c != null && c is not MedicalCart)
            .Distinct()
            .ToDictionary(c => c, c => c.AvailableItems.Where(i => i != null).ToList());

    /// <summary>
    /// Stocks the cabinets with exactly the inventory (see Plan) and returns what each cabinet got.
    /// </summary>
    public static Dictionary<MedicalContainer, List<MedicalItemData>> Populate(
        IEnumerable<MedicalContainer> containers,
        IReadOnlyList<MedicalItemData> inventory,
        MedicalContainer defaultCabinet = null) =>
        Populate(AuthoredLayout(containers), inventory, defaultCabinet);

    /// <summary>Same, from a layout recorded earlier (so a restock still follows the scene's cabinet roles).</summary>
    public static Dictionary<MedicalContainer, List<MedicalItemData>> Populate(
        IReadOnlyDictionary<MedicalContainer, List<MedicalItemData>> authored,
        IReadOnlyList<MedicalItemData> inventory,
        MedicalContainer defaultCabinet = null)
    {
        Dictionary<MedicalContainer, List<MedicalItemData>> stock = Plan(authored, inventory, defaultCabinet);

        foreach (KeyValuePair<MedicalContainer, List<MedicalItemData>> pair in stock)
        {
            if (pair.Key != null)
                pair.Key.InitializeStock(pair.Value);
        }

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
        MedicalContainer defaultCabinet = null) =>
        Plan(AuthoredLayout(containers), inventory, defaultCabinet);

    public static Dictionary<MedicalContainer, List<MedicalItemData>> Plan(
        IReadOnlyDictionary<MedicalContainer, List<MedicalItemData>> authored,
        IReadOnlyList<MedicalItemData> inventory,
        MedicalContainer defaultCabinet = null)
    {
        var stock = new Dictionary<MedicalContainer, List<MedicalItemData>>();
        if (authored == null || authored.Count == 0 || inventory == null)
            return stock;

        var placed = new HashSet<MedicalItemData>();
        MedicalContainer first = null;
        foreach (KeyValuePair<MedicalContainer, List<MedicalItemData>> cabinet in authored)
        {
            if (cabinet.Key == null || cabinet.Key is MedicalCart)
                continue;

            first ??= cabinet.Key;
            var items = new List<MedicalItemData>();
            foreach (MedicalItemData item in cabinet.Value)
            {
                if (item != null && inventory.Contains(item) && !items.Contains(item))
                {
                    items.Add(item);
                    placed.Add(item);
                }
            }

            stock.Add(cabinet.Key, items);
        }

        if (first == null)
            return stock;

        MedicalContainer fallback = defaultCabinet != null && stock.ContainsKey(defaultCabinet) ? defaultCabinet : first;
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
