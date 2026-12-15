using System.Collections.Generic;

public enum BotTaskKind { Idle, Treat, Refuel }

/// <summary>One thing a bot decides to do next.</summary>
public readonly struct BotTask
{
    public readonly BotTaskKind Kind;
    public readonly BasePatient Patient;
    public readonly VendingMachine Machine;

    private BotTask(BotTaskKind kind, BasePatient patient, VendingMachine machine)
    {
        Kind = kind;
        Patient = patient;
        Machine = machine;
    }

    public static BotTask Idle => new(BotTaskKind.Idle, null, null);
    public static BotTask Treat(BasePatient patient) => new(BotTaskKind.Treat, patient, null);
    public static BotTask Refuel(VendingMachine machine) => new(BotTaskKind.Refuel, null, machine);
}

/// <summary>
/// A bot's decision-making only: what to do next, where to look for a cure, when to sprint and when to
/// drop the current errand. Executing decisions is BotController's job; sensing is BotWorldView's.
/// </summary>
public interface IBotStrategy
{
    string Name { get; }

    BotTask Choose(BotWorldView world, BotBody body);

    /// <summary>Closets to check for this symptom, in order.</summary>
    IEnumerable<MedicalContainer> ClosetsToTry(BotWorldView world, BotBody body, SymptomData symptom);

    bool ShouldSprint(BotWorldView world, BotTask task);

    /// <summary>Asked periodically while fetching an item: drop the errand for something more pressing?</summary>
    bool ShouldAbandon(BotWorldView world, BotBody body, BotTask current);
}
