using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>Averages shift records per (setting, bot) and writes them as a summary CSV next to the raw rows.</summary>
public static class ExperimentSummary
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Header =>
        "setting,bot,runs,win_rate,defeats_dismissed,defeats_hungry,defeats_asleep,requests,treated,expired,success_rate," +
        "wrong_treatments,avg_wait_s,max_wait_s,avg_treat_s,avg_concurrent,max_concurrent,energy_visits,wake_visits," +
        "restoring_s,idle_s,distance_m,min_energy,min_wake,penalty_total,penalty_expired,penalty_wrong,played_s";

    public static void Write(string path, IReadOnlyList<ShiftRecord> records)
    {
        var lines = new List<string> { Header };
        foreach (var group in records.GroupBy(r => (r.Setting, r.Bot)))
        {
            List<ShiftRecord> g = group.ToList();
            float Avg(System.Func<ShiftRecord, float> f) => g.Average(f);
            int treated = g.Sum(r => r.Treated), expired = g.Sum(r => r.Expired);
            float success = treated + expired > 0 ? (float)treated / (treated + expired) : 1f;
            var cells = new[]
            {
                group.Key.Setting, group.Key.Bot, g.Count.ToString(Inv),
                F((float)g.Count(r => r.Outcome == "Victory") / g.Count),
                g.Count(r => r.DefeatCause == "Dismissed").ToString(Inv),
                g.Count(r => r.DefeatCause == "TooHungry").ToString(Inv),
                g.Count(r => r.DefeatCause == "FellAsleep").ToString(Inv),
                F(Avg(r => r.Requests)), F(Avg(r => r.Treated)), F(Avg(r => r.Expired)), F(success),
                F(Avg(r => r.WrongTreatments)), F(Avg(r => r.AvgWait)), F(g.Max(r => r.MaxWait)), F(Avg(r => r.AvgTreatTime)),
                F(Avg(r => r.AvgConcurrent)), g.Max(r => r.MaxConcurrent).ToString(Inv),
                F(Avg(r => r.EnergyVisits)), F(Avg(r => r.WakefulnessVisits)), F(Avg(r => r.RestoringSeconds)),
                F(Avg(r => r.IdleSeconds)), F(Avg(r => r.Distance)), F(Avg(r => r.MinEnergy)), F(Avg(r => r.MinWakefulness)),
                F(Avg(r => r.PenaltyTotal)), F(Avg(r => r.PenaltyExpired)), F(Avg(r => r.PenaltyWrong)), F(Avg(r => r.SecondsPlayed)),
            };
            lines.Add(string.Join(",", cells));
        }
        File.WriteAllLines(path, lines);
    }

    private static string F(float v) => v.ToString("0.##", Inv);
}
