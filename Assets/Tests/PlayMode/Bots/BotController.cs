using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Carries out a strategy's decisions in the level, using only the player's means: walking
/// (BotNavigator), aiming and pressing E (BotInteraction), and the closet menu's buttons.
/// Runs after gameplay scripts each frame so it sees this frame's turn already applied.
/// Records how it spent its time; a technical failure (unreachable target, stuck) is reported in Failure.
/// </summary>
[DefaultExecutionOrder(1000)]
public class BotController : MonoBehaviour
{
    private const float ArriveDistance = 0.25f;
    private const float AimTimeoutSeconds = 3f;
    private const float ReactionTimeoutSeconds = 1.5f;
    private const float AbandonCheckIntervalSeconds = 0.5f;
    private const float IdleDecisionSeconds = 0.25f;
    private const float NoProgressSeconds = 30f;

    private IBotStrategy strategy;
    private BotWorldView world;
    private BotBody body;
    private BotNavigator navigator;
    private BotInteraction interactor;
    private System.Random rng;
    private float wrongItemChance;
    private BotTask current = BotTask.Idle;
    private bool running;

    public string StrategyName => strategy?.Name;
    public string Failure { get; private set; }

    /// <summary>What the bot is doing right now (for diagnostics in failure messages).</summary>
    public string Phase { get; private set; } = "starting";
    private float lastProgress;
    public float IdleSeconds { get; private set; }
    public float RestoringSeconds { get; private set; }
    public float DistanceTravelled => navigator?.DistanceTravelled ?? 0f;
    public int DeliberateWrongPicks { get; private set; }

    /// <summary>
    /// wrongItemChance: probability of taking a wrong item from a closet on purpose (imperfect-player model
    /// for measuring wrong-treatment penalties). Its own RNG, so the game's random sequence is untouched.
    /// </summary>
    public void Begin(IBotStrategy botStrategy, NurseFPSController nurse, BotInput input, int seed, float wrongChance = 0f)
    {
        strategy = botStrategy;
        world = new BotWorldView();
        input.Init(nurse);
        body = new BotBody(nurse, input);
        navigator = new BotNavigator(body);
        interactor = new BotInteraction(body);
        rng = new System.Random(seed);
        wrongItemChance = wrongChance;
        lastProgress = Time.time;
        running = true;
        StartCoroutine(Run());
    }

    public void Halt()
    {
        running = false;
        StopAllCoroutines();
        navigator?.Stop();
        body?.Input.ReleaseAll();
    }

    private void Update()
    {
        if (!running)
            return;

        // Like a player clicking back into the game whenever the mouse got freed outside a menu.
        if (Cursor.lockState != CursorLockMode.Locked && (world.ClosetUI == null || !world.ClosetUI.IsOpen))
            Cursor.lockState = CursorLockMode.Locked;

        navigator.Tick(strategy.ShouldSprint(world, current));
        if (current.Kind == BotTaskKind.Idle) IdleSeconds += Time.deltaTime;
        if (current.Kind == BotTaskKind.Refuel) RestoringSeconds += Time.deltaTime;

        // Watchdog: busy (not idle) yet nothing has worked for a long time = a bot bug, not a game result.
        if (current.Kind == BotTaskKind.Idle)
            lastProgress = Time.time;
        else if (Failure == null && Time.time - lastProgress > NoProgressSeconds)
            Failure = $"no progress for {NoProgressSeconds} s while '{Phase}' at {body.Position} " +
                      $"({body.Input.DeviceState}, cursor {Cursor.lockState}, move input {body.Controller.moveAction.ReadValue<Vector2>()})";
    }

    private IEnumerator Run()
    {
        while (running && Failure == null)
        {
            if (world.ClosetUI != null && world.ClosetUI.IsOpen)
                world.ClosetUI.Close(); // never leave a menu open between errands

            current = strategy.Choose(world, body);
            Phase = current.Kind.ToString();
            switch (current.Kind)
            {
                case BotTaskKind.Treat:
                    yield return Treat(current.Patient);
                    break;
                case BotTaskKind.Refuel:
                    yield return Refuel(current.Machine);
                    break;
                default:
                    yield return WaitGameSeconds(IdleDecisionSeconds);
                    break;
            }
        }
        navigator.Stop();
    }

    // ------------------------------------------------------------- errands

    private IEnumerator Treat(BasePatient patient)
    {
        SymptomData symptom = patient.CurrentSymptom;
        bool Gone() => patient == null || patient.CurrentSymptom != symptom;

        if (!world.HeldItemTreats(body.Carrier, symptom))
        {
            bool gotIt = false;
            foreach (MedicalContainer closet in strategy.ClosetsToTry(world, body, symptom).ToList())
            {
                var outcome = new Outcome();
                yield return WalkTo(closet.GetComponentInChildren<NurseInteractable>(), () => Gone() || Abandon(), outcome);
                if (!outcome.Reached || Failure != null)
                    yield break;

                yield return Use(closet.GetComponentInChildren<NurseInteractable>(), () => world.ClosetUI.IsOpen, outcome);
                if (!outcome.Done)
                    continue;

                world.RememberStock(closet, world.ClosetUI.VisibleEntries);
                MedicalItemButton pick = PickEntry(world.ClosetUI.VisibleEntries.ToList(), symptom);
                if (pick == null)
                {
                    world.ClosetUI.Close();
                    yield return null;
                    continue;
                }

                if (body.Carrier.IsHolding)
                    world.ClosetUI.PutBack(); // the "Put back" button: hands must be free to take something
                pick.Select();                // the item's "Take" button (closes the menu)
                yield return null;
                gotIt = body.Carrier.IsHolding;
                break;
            }

            if (!gotIt || Gone())
                yield break;
        }

        var delivery = new Outcome();
        NurseInteractable bed = patient.GetComponent<NurseInteractable>();
        yield return WalkTo(bed, Gone, delivery);
        if (!delivery.Reached || Failure != null)
            yield break;

        bool rejected = false;
        void OnRejected(BasePatient p, ItemData _) => rejected |= p == patient;
        patient.TreatmentRejected += OnRejected;
        yield return Use(bed, () => Gone() || rejected, delivery);
        patient.TreatmentRejected -= OnRejected;
    }

    private IEnumerator Refuel(VendingMachine machine)
    {
        bool used = false;
        void OnUsed(VendingMachine _) => used = true;
        machine.Used += OnUsed;

        var outcome = new Outcome();
        NurseInteractable target = machine.GetComponentInChildren<NurseInteractable>();
        yield return WalkTo(target, () => false, outcome);
        if (outcome.Reached && Failure == null)
            yield return Use(target, () => used, outcome);

        machine.Used -= OnUsed;
    }

    private MedicalItemButton PickEntry(List<MedicalItemButton> entries, SymptomData symptom)
    {
        List<MedicalItemButton> cures = entries.Where(e => BotWorldView.TreatsLineNames(e.ShownTreats, symptom)).ToList();
        if (cures.Count == 0)
            return null;

        List<MedicalItemButton> wrong = entries.Except(cures).ToList();
        if (wrong.Count > 0 && rng.NextDouble() < wrongItemChance)
        {
            DeliberateWrongPicks++;
            return wrong[rng.Next(wrong.Count)];
        }
        return cures[0];
    }

    private float nextAbandonCheck;

    private bool Abandon()
    {
        if (Time.time < nextAbandonCheck)
            return false;

        nextAbandonCheck = Time.time + AbandonCheckIntervalSeconds;
        return strategy.ShouldAbandon(world, body, current);
    }

    // ------------------------------------------------------------- movement and use

    private class Outcome
    {
        public bool Reached;
        public bool Done;
    }

    private IEnumerator WalkTo(NurseInteractable target, Func<bool> abort, Outcome outcome)
    {
        outcome.Reached = false;
        if (target == null)
        {
            Failure = "missing interactable";
            yield break;
        }

        Phase = "walking to " + target.name;
        IReadOnlyList<Vector3> spots = interactor.StandingSpots(target);
        if (spots.Count == 0)
        {
            Failure = $"no reachable spot to use {target.name}";
            yield break;
        }

        foreach (Vector3 spot in spots)
        {
            if (!navigator.GoTo(spot, ArriveDistance))
                continue;

            while (navigator.IsMoving)
            {
                if (abort())
                {
                    navigator.Stop();
                    yield break;
                }
                yield return null;
            }

            if (navigator.Arrived)
            {
                outcome.Reached = true;
                yield break;
            }
        }

        Failure = $"stuck on the way to {target.name} at {body.Position}";
    }

    private IEnumerator Use(NurseInteractable target, Func<bool> done, Outcome outcome)
    {
        outcome.Done = false;
        Phase = "using " + target.name;
        float aimUntil = Time.time + AimTimeoutSeconds;
        while (!interactor.AimAndPress(target))
        {
            if (Time.time > aimUntil)
                yield break; // couldn't get it under the crosshair: the caller decides what next
            yield return null;
        }

        float until = Time.time + ReactionTimeoutSeconds;
        while (Time.time <= until)
        {
            yield return null;
            if (done())
            {
                outcome.Done = true;
                lastProgress = Time.time;
                yield break;
            }
        }
    }

    private static IEnumerator WaitGameSeconds(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until)
            yield return null;
    }
}
