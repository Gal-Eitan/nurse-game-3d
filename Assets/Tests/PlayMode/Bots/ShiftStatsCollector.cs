using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Observes one shift through gameplay events only (requests, penalties, restores, vending use, shift
/// end) and per-frame sampling (concurrent requests, resources, nurse movement). Never changes gameplay.
/// Unsubscribes when the shift ends or the object goes away.
/// </summary>
public class ShiftStatsCollector : MonoBehaviour
{
    private PatientRequestTracker tracker;
    private PlayerStats stats;
    private ShiftTimer timer;
    private readonly List<VendingMachine> machines = new();
    private readonly Dictionary<BasePatient, float> openedAt = new();
    private readonly List<float> waits = new();
    private readonly List<float> treatTimes = new();
    private float concurrentIntegral, sampledSeconds, startTime;
    private bool subscribed, ending;
    private int penaltyEventsAtLastExpiry;

    public ShiftRecord Record { get; private set; }
    public bool Finished { get; private set; }

    public void Begin(ShiftRecord record)
    {
        Record = record;
        tracker = FindAnyObjectByType<PatientRequestTracker>();
        stats = FindAnyObjectByType<PlayerStats>();
        timer = FindAnyObjectByType<ShiftTimer>();
        machines.AddRange(FindObjectsByType<VendingMachine>(FindObjectsSortMode.None));

        record.Patients = tracker.Patients.Count(p => p != null && p.isActiveAndEnabled);
        record.ShiftSeconds = timer.TotalSeconds;
        startTime = Time.time;

        tracker.RequestAdded += OnAdded;
        tracker.RequestRemoved += OnRemoved;
        tracker.TreatmentRejected += OnRejected;
        tracker.PatientDied += OnDied;
        stats.PenaltyApplied += OnPenalty;
        stats.StatChanged += OnStat;
        stats.onGameOver.AddListener(OnGameOver);
        timer.onShiftEnd.AddListener(OnShiftEnd);
        foreach (VendingMachine m in machines) m.Used += OnUsed;
        subscribed = true;

        foreach (BasePatient p in tracker.ActiveRequests) OnAdded(p);
    }

    private void Update()
    {
        if (ending && !Finished)
        {
            // One frame after the end: events raised in the same frame as the ending (e.g. the request
            // whose expiry penalty dismissed the nurse) have been counted.
            Finalise();
            return;
        }

        if (!subscribed || ending)
            return;

        int active = tracker.ActiveRequests.Count;
        concurrentIntegral += active * Time.deltaTime;
        sampledSeconds += Time.deltaTime;
        Record.MaxConcurrent = Mathf.Max(Record.MaxConcurrent, active);
    }

    private void OnAdded(BasePatient p)
    {
        openedAt[p] = Time.time;
        Record.Requests++;
    }

    private void OnRemoved(BasePatient p, RequestEndReason reason)
    {
        if (!openedAt.TryGetValue(p, out float opened))
            return;

        openedAt.Remove(p);
        float wait = Time.time - opened;
        waits.Add(wait);
        if (reason == RequestEndReason.Treated)
        {
            Record.Treated++;
            treatTimes.Add(wait);
        }
        else if (reason == RequestEndReason.Expired)
        {
            Record.Expired++;
            // An expiry's penalty is reported before its removal; none means the game was already over.
            if (Record.PenaltyEventsExpired == penaltyEventsAtLastExpiry && stats.GetValue(PlayerStats.Stat.DistanceFromDismissal) <= 0f)
                Record.ExpiredAfterGameOver++;
            penaltyEventsAtLastExpiry = Record.PenaltyEventsExpired;
        }
    }

    private void OnRejected(BasePatient p, ItemData item)
    {
        if (item != null) Record.WrongTreatments++; // empty-handed attempts aren't treatments
    }

    private void OnDied(BasePatient p) => Record.Deaths++;

    private void OnPenalty(PenaltyCause cause, float amount)
    {
        Record.PenaltyTotal += amount;
        switch (cause)
        {
            case PenaltyCause.ExpiredRequest:
                Record.PenaltyExpired += amount;
                Record.PenaltyEventsExpired++;
                break;
            case PenaltyCause.WrongTreatment:
                Record.PenaltyWrong += amount;
                Record.PenaltyEventsWrong++;
                break;
            default:
                Record.PenaltyOther += amount;
                break;
        }
    }

    private void OnStat(PlayerStats.Stat stat, float value)
    {
        if (stat == PlayerStats.Stat.Energy) Record.MinEnergy = Mathf.Min(Record.MinEnergy, value);
        if (stat == PlayerStats.Stat.Wakefulness) Record.MinWakefulness = Mathf.Min(Record.MinWakefulness, value);
    }

    private void OnUsed(VendingMachine m)
    {
        if (m.RestoredStat == VendingMachine.StatType.Energy) Record.EnergyVisits++;
        else Record.WakefulnessVisits++;
    }

    private void OnShiftEnd() => Finish("Victory", "");

    private void OnGameOver()
    {
        string cause = stats.GetValue(PlayerStats.Stat.DistanceFromDismissal) <= 0f ? "Dismissed"
            : stats.GetValue(PlayerStats.Stat.Energy) <= 0f ? "TooHungry" : "FellAsleep";
        Finish("Defeat", cause);
    }

    private void Finish(string result, string cause)
    {
        if (ending)
            return;

        ending = true;
        Record.Outcome = result;
        Record.DefeatCause = cause;
        Record.SecondsPlayed = Time.time - startTime;
    }

    private void Finalise()
    {
        Finished = true;
        Record.AvgWait = waits.Count > 0 ? waits.Average() : 0f;
        Record.MaxWait = waits.Count > 0 ? waits.Max() : 0f;
        Record.AvgTreatTime = treatTimes.Count > 0 ? treatTimes.Average() : 0f;
        Record.AvgConcurrent = sampledSeconds > 0f ? concurrentIntegral / sampledSeconds : 0f;
        Unsubscribe();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (!subscribed)
            return;

        subscribed = false;
        if (tracker != null)
        {
            tracker.RequestAdded -= OnAdded;
            tracker.RequestRemoved -= OnRemoved;
            tracker.TreatmentRejected -= OnRejected;
            tracker.PatientDied -= OnDied;
        }
        if (stats != null)
        {
            stats.PenaltyApplied -= OnPenalty;
            stats.StatChanged -= OnStat;
            stats.onGameOver.RemoveListener(OnGameOver);
        }
        if (timer != null) timer.onShiftEnd.RemoveListener(OnShiftEnd);
        foreach (VendingMachine m in machines)
            if (m != null) m.Used -= OnUsed;
    }
}
