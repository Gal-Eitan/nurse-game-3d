using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// What a bot may know, limited to what a player sees: patients' symptoms and remaining time (bubble
/// and patient monitor), its own stats (HUD), the shift clock, the closets and machines it can walk to,
/// and the closet contents it has looked at (each item's "Treats" line).
/// </summary>
public class BotWorldView
{
    public readonly PlayerStats Stats;
    public readonly ShiftTimer Timer;
    public readonly PatientRequestTracker Tracker;
    public readonly MedicalContainerUI ClosetUI;
    public readonly IReadOnlyList<MedicalContainer> Closets;
    public readonly IReadOnlyList<VendingMachine> Machines;

    private readonly Dictionary<MedicalContainer, List<(MedicalItemData item, string treats)>> seenStock = new();

    public BotWorldView()
    {
        Stats = Object.FindAnyObjectByType<PlayerStats>();
        Timer = Object.FindAnyObjectByType<ShiftTimer>();
        Tracker = Object.FindAnyObjectByType<PatientRequestTracker>();
        ClosetUI = Object.FindAnyObjectByType<MedicalContainerUI>(FindObjectsInactive.Include);
        // Supply closets only: a medical cart starts empty and is the player's own storage, which the bots
        // don't use (so they play exactly as they did when the balancing experiments were run).
        Closets = Object.FindObjectsByType<MedicalContainer>(FindObjectsSortMode.None)
            .Where(c => c is not MedicalCart).OrderBy(c => c.name).ToList();
        Machines = Object.FindObjectsByType<VendingMachine>(FindObjectsSortMode.None).OrderBy(m => m.name).ToList();
    }

    /// <summary>Active requests in the order they appeared (oldest first).</summary>
    public IReadOnlyList<BasePatient> Requests => Tracker.ActiveRequests;

    public float Energy => Stats.GetValue(PlayerStats.Stat.Energy);
    public float Wakefulness => Stats.GetValue(PlayerStats.Stat.Wakefulness);

    public VendingMachine MachineFor(VendingMachine.StatType stat) => Machines.FirstOrDefault(m => m.RestoredStat == stat);

    /// <summary>Does this "Treats: A, B" line name the symptom?</summary>
    public static bool TreatsLineNames(string treatsLine, SymptomData symptom)
    {
        if (string.IsNullOrEmpty(treatsLine) || symptom == null)
            return false;

        int colon = treatsLine.IndexOf(':');
        string list = colon >= 0 ? treatsLine.Substring(colon + 1) : treatsLine;
        return list.Split(',').Any(s => s.Trim() == symptom.DisplayName);
    }

    public void RememberStock(MedicalContainer closet, IEnumerable<MedicalItemButton> entries) =>
        seenStock[closet] = entries.Select(e => (e.Item, e.ShownTreats)).ToList();

    public bool HasSeen(MedicalContainer closet) => seenStock.ContainsKey(closet);

    /// <summary>A closet the bot has looked into that stocks a cure, if it remembers one.</summary>
    public bool KnownStocks(MedicalContainer closet, SymptomData symptom) =>
        seenStock.TryGetValue(closet, out var stock) && stock.Any(s => TreatsLineNames(s.treats, symptom));

    /// <summary>The held item cures this symptom, judging by the Treats line the bot read when taking it.</summary>
    public bool HeldItemTreats(NurseItemCarrier carrier, SymptomData symptom)
    {
        if (carrier == null || !(carrier.HeldItem is MedicalItemData held))
            return false;

        return seenStock.Values.SelectMany(s => s).Any(s => s.item == held && TreatsLineNames(s.treats, symptom));
    }
}

