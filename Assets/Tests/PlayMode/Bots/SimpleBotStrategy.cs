using System.Collections.Generic;

/// <summary>
/// Bot 1, reactive: tops up a resource once it falls below a fixed threshold, otherwise treats the
/// oldest request, checking the closets in a fixed order until one stocks a cure. No route
/// optimisation, no memory of closet contents, never sprints, never changes its mind.
/// </summary>
public class SimpleBotStrategy : IBotStrategy
{
    public const float DefaultLowResourceThreshold = 30f;

    private readonly float lowThreshold;

    public SimpleBotStrategy(float lowResourceThreshold = DefaultLowResourceThreshold) => lowThreshold = lowResourceThreshold;

    public string Name => "Simple";

    public BotTask Choose(BotWorldView world, BotBody body)
    {
        if (world.Energy < lowThreshold && world.MachineFor(VendingMachine.StatType.Energy) != null)
            return BotTask.Refuel(world.MachineFor(VendingMachine.StatType.Energy));
        if (world.Wakefulness < lowThreshold && world.MachineFor(VendingMachine.StatType.Wakefulness) != null)
            return BotTask.Refuel(world.MachineFor(VendingMachine.StatType.Wakefulness));

        return world.Requests.Count > 0 ? BotTask.Treat(world.Requests[0]) : BotTask.Idle;
    }

    public IEnumerable<MedicalContainer> ClosetsToTry(BotWorldView world, BotBody body, SymptomData symptom) => world.Closets;

    public bool ShouldSprint(BotWorldView world, BotTask task) => false;

    public bool ShouldAbandon(BotWorldView world, BotBody body, BotTask current) => false;
}
