using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Bot 2, planning: estimates each visible request's completion time (walk to the closet it remembers
/// stocking a cure, or the nearest unexplored one, then to the patient, plus interaction time), and
/// treats the request with the least slack that can still be saved. Refuels before a resource gets
/// critical and proactively when there's nothing urgent; sprints when time is short and energy allows;
/// re-plans while fetching if another request becomes clearly more pressing. Uses only what the player
/// sees (symptoms, remaining time on the monitor, its stats, closet contents it has looked at).
/// </summary>
public class AdvancedBotStrategy : IBotStrategy
{
    private const float CriticalResource = 20f;
    private const float LowResource = 40f;
    private const float ProactiveResource = 70f;
    private const float SecondsPerInteraction = 1.5f;
    private const float SprintWhenRemainingBelowSeconds = 40f;
    private const float SprintMinEnergy = 45f;
    private const float SwitchMarginSeconds = 8f;

    public string Name => "Advanced";

    public BotTask Choose(BotWorldView world, BotBody body)
    {
        VendingMachine food = world.MachineFor(VendingMachine.StatType.Energy);
        VendingMachine coffee = world.MachineFor(VendingMachine.StatType.Wakefulness);

        // Never let a resource run out.
        if (world.Energy < CriticalResource && food != null) return BotTask.Refuel(food);
        if (world.Wakefulness < CriticalResource && coffee != null) return BotTask.Refuel(coffee);

        (BasePatient best, float slack) = MostPressing(world, body);
        VendingMachine low = Lowest(world, food, coffee, LowResource);
        if (best != null)
        {
            // Top up first if the detour still leaves time to save the patient.
            if (low != null && slack > Detour(world, body, low, best))
                return BotTask.Refuel(low);
            return BotTask.Treat(best);
        }

        VendingMachine topUp = Lowest(world, food, coffee, ProactiveResource);
        return topUp != null ? BotTask.Refuel(topUp) : BotTask.Idle;
    }

    public IEnumerable<MedicalContainer> ClosetsToTry(BotWorldView world, BotBody body, SymptomData symptom)
    {
        Vector3 from = body.Position;
        return world.Closets
            .OrderBy(c => world.KnownStocks(c, symptom) ? 0 : world.HasSeen(c) ? 2 : 1)
            .ThenBy(c => BotNavigator.PathLength(from, c.transform.position));
    }

    public bool ShouldSprint(BotWorldView world, BotTask task)
    {
        if (task.Kind != BotTaskKind.Treat || task.Patient == null || !task.Patient.HasActiveRequest)
            return false;
        return world.Energy > SprintMinEnergy && task.Patient.RemainingTime < SprintWhenRemainingBelowSeconds;
    }

    public bool ShouldAbandon(BotWorldView world, BotBody body, BotTask current)
    {
        if (current.Kind != BotTaskKind.Treat || current.Patient == null || !current.Patient.HasActiveRequest)
            return false;

        float currentSlack = current.Patient.RemainingTime - Estimate(world, body, current.Patient);
        (BasePatient best, float bestSlack) = MostPressing(world, body);
        return best != null && best != current.Patient && currentSlack > 0f && bestSlack + SwitchMarginSeconds < currentSlack;
    }

    // ------------------------------------------------------------- estimates

    private (BasePatient patient, float slack) MostPressing(BotWorldView world, BotBody body)
    {
        BasePatient best = null;
        float bestSlack = float.PositiveInfinity;
        BasePatient fallback = null;
        float fallbackEstimate = float.PositiveInfinity;

        foreach (BasePatient p in world.Requests)
        {
            float estimate = Estimate(world, body, p);
            float slack = p.HasDeadline ? p.RemainingTime - estimate : float.MaxValue;
            if (slack >= 0f && slack < bestSlack)
            {
                best = p;
                bestSlack = slack;
            }
            if (estimate < fallbackEstimate)
            {
                fallback = p;
                fallbackEstimate = estimate;
            }
        }

        // Nobody can be saved in time: at least do the quickest one.
        return best != null ? (best, bestSlack) : (fallback, fallback != null ? fallback.RemainingTime - fallbackEstimate : 0f);
    }

    /// <summary>Seconds to fetch a cure and deliver it, at walking speed.</summary>
    private static float Estimate(BotWorldView world, BotBody body, BasePatient patient)
    {
        float speed = body.Controller.walkSpeed;
        Vector3 bed = patient.transform.position;
        if (world.HeldItemTreats(body.Carrier, patient.CurrentSymptom))
            return BotNavigator.PathLength(body.Position, bed) / speed + SecondsPerInteraction;

        MedicalContainer closet = world.Closets
            .OrderBy(c => world.KnownStocks(c, patient.CurrentSymptom) ? 0 : world.HasSeen(c) ? 2 : 1)
            .ThenBy(c => BotNavigator.PathLength(body.Position, c.transform.position))
            .FirstOrDefault();
        if (closet == null)
            return float.PositiveInfinity;

        float walk = BotNavigator.PathLength(body.Position, closet.transform.position) +
                     BotNavigator.PathLength(closet.transform.position, bed);
        return walk / speed + 2f * SecondsPerInteraction;
    }

    private static float Detour(BotWorldView world, BotBody body, VendingMachine machine, BasePatient patient)
    {
        float speed = body.Controller.walkSpeed;
        float via = BotNavigator.PathLength(body.Position, machine.transform.position) +
                    BotNavigator.PathLength(machine.transform.position, patient.transform.position);
        float direct = BotNavigator.PathLength(body.Position, patient.transform.position);
        return (via - direct) / speed + SecondsPerInteraction;
    }

    private static VendingMachine Lowest(BotWorldView world, VendingMachine food, VendingMachine coffee, float below)
    {
        bool energyLow = food != null && world.Energy < below;
        bool wakeLow = coffee != null && world.Wakefulness < below;
        if (energyLow && (!wakeLow || world.Energy <= world.Wakefulness)) return food;
        return wakeLow ? coffee : null;
    }
}
