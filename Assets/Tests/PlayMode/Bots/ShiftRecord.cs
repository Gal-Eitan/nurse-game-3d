using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>One simulated shift's settings and measurements, written as one CSV row.</summary>
public class ShiftRecord
{
    public string Experiment, Level, Bot, Setting;
    public int Seed;
    public ExperimentConfig Config;

    public string Outcome = "Unfinished", DefeatCause = "";
    public float ShiftSeconds, SecondsPlayed;
    public int Patients, Requests, Treated, Expired, WrongTreatments, Deaths;
    public float AvgWait, MaxWait, AvgTreatTime, AvgConcurrent;
    public int MaxConcurrent;
    public int EnergyVisits, WakefulnessVisits;
    public float RestoringSeconds, IdleSeconds, Distance;
    public float MinEnergy = 100f, MinWakefulness = 100f;
    public float PenaltyTotal, PenaltyExpired, PenaltyWrong, PenaltyOther;
    public int PenaltyEventsExpired, PenaltyEventsWrong;

    /// <summary>
    /// Requests that expired after the nurse was already dismissed (in the same moment as the dismissal):
    /// the game applies no penalty after game over. Used by the runner's consistency check; not a CSV column.
    /// </summary>
    public int ExpiredAfterGameOver;
    public int DeliberateWrongPicks;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Header => string.Join(",", new[]
    {
        "experiment", "level", "bot", "setting", "seed",
        "patients_cfg", "energy_restore", "wake_restore", "min_interval", "max_interval", "deadline", "max_concurrent_cfg",
        "expiry_penalty", "wrong_penalty", "wrong_item_chance",
        "outcome", "defeat_cause", "shift_s", "played_s",
        "patients", "requests", "treated", "expired", "wrong_treatments", "deaths",
        "avg_wait_s", "max_wait_s", "avg_treat_s", "avg_concurrent", "max_concurrent",
        "energy_visits", "wake_visits", "restoring_s", "idle_s", "distance_m",
        "min_energy", "min_wake", "penalty_total", "penalty_expired", "penalty_wrong", "penalty_other",
        "penalty_events_expired", "penalty_events_wrong", "deliberate_wrong_picks",
    });

    public string ToCsv()
    {
        string F(float v) => v.ToString("0.##", Inv);
        string O(float? v) => v.HasValue ? F(v.Value) : "";
        string Oi(int? v) => v.HasValue ? v.Value.ToString(Inv) : "";
        ExperimentConfig c = Config ?? new ExperimentConfig();
        var cells = new List<string>
        {
            Experiment, Level, Bot, Setting, Seed.ToString(Inv),
            Oi(c.Patients), O(c.EnergyRestore), O(c.WakefulnessRestore), O(c.MinRequestInterval), O(c.MaxRequestInterval),
            O(c.RequestDuration), Oi(c.MaxSimultaneousRequests), O(c.ExpiryPenalty), O(c.WrongTreatmentPenalty), F(c.WrongItemChance),
            Outcome, DefeatCause, F(ShiftSeconds), F(SecondsPlayed),
            Patients.ToString(Inv), Requests.ToString(Inv), Treated.ToString(Inv), Expired.ToString(Inv),
            WrongTreatments.ToString(Inv), Deaths.ToString(Inv),
            F(AvgWait), F(MaxWait), F(AvgTreatTime), F(AvgConcurrent), MaxConcurrent.ToString(Inv),
            EnergyVisits.ToString(Inv), WakefulnessVisits.ToString(Inv), F(RestoringSeconds), F(IdleSeconds), F(Distance),
            F(MinEnergy), F(MinWakefulness), F(PenaltyTotal), F(PenaltyExpired), F(PenaltyWrong), F(PenaltyOther),
            PenaltyEventsExpired.ToString(Inv), PenaltyEventsWrong.ToString(Inv), DeliberateWrongPicks.ToString(Inv),
        };
        return string.Join(",", cells.Select(Escape));
    }

    private static string Escape(string s) =>
        s == null ? "" : s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
