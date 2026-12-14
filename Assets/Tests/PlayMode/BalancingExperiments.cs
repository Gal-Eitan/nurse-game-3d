#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>
/// Gameplay balancing experiments: each test sweeps one parameter (others at the level's baseline unless
/// stated), plays whole shifts with both bots and the same seeds per setting, and writes raw rows and a
/// per-setting summary to PlaytestResults/. Explicit: they take minutes to hours, so they only run when
/// selected by name (Test Runner, or run_tests with test_names). See BOT_FEEDBACK.md for the results.
/// </summary>
[Explicit, Category("Experiment")]
public class BalancingExperiments
{
    /// <summary>Repetitions (seeds) per setting and bot.</summary>
    public const int Repetitions = 5;
    public const float SpeedUp = BotShiftRunner.DefaultSpeedUp;
    private const int FirstSeed = 1;
    private const int TimeoutMs = int.MaxValue;
    private const string BalancingLevel = "Medium";
    private const float SmokeSpeedUp = 8f; // the speed the first smoke runs used

    /// <summary>
    /// Each level's built values for the per-level sweeps (Easy/Medium/HardLevelBuilder; the builders live in
    /// the editor assembly, which this test assembly can't reference). Interval sweeps keep each level's
    /// spread between the shortest and longest gap; every sweep includes the level's own value.
    /// </summary>
    private static readonly (string level, float minInterval, float intervalSpread, float deadline)[] LevelsAsBuilt =
    {
        ("Easy", 10f, 10f, 120f),
        ("Medium", 8f, 8f, 90f),
        ("Hard", 8f, 8f, 75f),
    };

    private static readonly float[] IntervalSweep = { 15f, 30f, 45f, 60f, 90f };
    private static readonly float[] DeadlineSweep = { 20f, 30f, 45f, 60f, 90f };

    /// <summary>The sweep's values plus the level's own value, in ascending order.</summary>
    private static IEnumerable<float> WithBaseline(IEnumerable<float> sweep, float asBuilt) =>
        sweep.Append(asBuilt).Distinct().OrderBy(v => v);

    // Medium's built-in values (MediumLevelBuilder), included in sweeps as the baseline point.
    private const float MediumExpiryPenalty = 12f;

    /// <summary>Chance the imperfect bots take a wrong item, to produce wrong-treatment measurements.</summary>
    private const float ImperfectWrongItemChance = 0.25f;

    private static readonly (string name, Func<IBotStrategy> make)[] Bots =
    {
        ("Simple", () => new SimpleBotStrategy()),
        ("Advanced", () => new AdvancedBotStrategy()),
    };

    // ------------------------------------------------------------- helpers

    private static IEnumerator Sweep(string experiment, IEnumerable<(string level, string setting, ExperimentConfig config)> settings)
    {
        string path = ResultsWriter.Start(experiment + ".csv");
        var records = new List<ShiftRecord>();
        var failures = new List<string>();
        foreach ((string level, string setting, ExperimentConfig config) in settings)
            foreach ((string _, Func<IBotStrategy> make) in Bots)
                for (int seed = FirstSeed; seed < FirstSeed + Repetitions; seed++)
                {
                    ShiftRecord record = null;
                    yield return BotShiftRunner.Run(level, make, config, seed, experiment, $"{level} {setting}", r => record = r, SpeedUp);
                    ResultsWriter.Append(path, record);
                    if (record.Outcome == BotShiftRunner.TechnicalFailure)
                        failures.Add($"{record.Bot} {record.Setting} seed {record.Seed}: {record.DefeatCause}");
                    else
                        records.Add(record);
                }

        ExperimentSummary.Write(Path.Combine(ResultsWriter.Folder, experiment + "_summary.csv"), records);
        Assert.IsNotEmpty(records, "statistics were collected");
        Assert.IsEmpty(failures, "technical failures: " + string.Join("; ", failures));
    }

    /// <summary>The level exactly as built: the reference every sweep is compared with.</summary>
    private static (string, string, ExperimentConfig) Baseline(string level) => (level, "baseline", new ExperimentConfig());

    private static IEnumerable<(string, string, ExperimentConfig)> Values<T>(string level, string label, IEnumerable<T> values,
        Func<T, ExperimentConfig> config)
    {
        foreach (T v in values)
            yield return (level, $"{label}={v}", config(v));
    }

    // ------------------------------------------------------------- experiments

    /// <summary>Speed check: the same Easy shift at a higher speed-up must give the same picture as the smoke runs.</summary>
    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E0_SpeedUpCheck()
    {
        string path = ResultsWriter.Start("e0_speedup_check.csv");
        foreach (float speed in new[] { SmokeSpeedUp, BotShiftRunner.DefaultSpeedUp })
        {
            ShiftRecord record = null;
            yield return BotShiftRunner.Run("Easy", () => new SimpleBotStrategy(), new ExperimentConfig(), FirstSeed,
                "speedup", $"x{speed}", r => record = r, speed);
            ResultsWriter.Append(path, record);
        }
    }

    /// <summary>Framework check before the long sweeps: one run per bot with the most patients each level fits.</summary>
    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E0_FrameworkProbe()
    {
        string path = ResultsWriter.Start("e0_framework_probe.csv");
        var failures = new List<string>();
        foreach ((string level, int patients) in new[] { ("Easy", 5), ("Medium", 7), ("Hard", 9) })
            foreach ((string _, Func<IBotStrategy> make) in Bots)
            {
                ShiftRecord record = null;
                yield return BotShiftRunner.Run(level, make, new ExperimentConfig { Patients = patients }, FirstSeed,
                    "probe", $"{level} patients={patients}", r => record = r);
                ResultsWriter.Append(path, record);
                if (record.Outcome == BotShiftRunner.TechnicalFailure)
                    failures.Add($"{record.Bot} {record.Setting}: {record.DefeatCause}");
            }
        Assert.IsEmpty(failures, "technical failures: " + string.Join("; ", failures));
    }

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E1_PatientCount()
    {
        var settings = new List<(string, string, ExperimentConfig)>();
        settings.AddRange(Values("Easy", "patients", new[] { 2, 3, 4, 5 }, n => new ExperimentConfig { Patients = n }));
        settings.AddRange(Values("Medium", "patients", new[] { 4, 5, 6, 7 }, n => new ExperimentConfig { Patients = n }));
        settings.AddRange(Values("Hard", "patients", new[] { 6, 7, 8, 9 }, n => new ExperimentConfig { Patients = n }));
        yield return Sweep("e1_patient_count", settings);
    }

    /// <summary>Q2 on every level: how much the food and coffee machines restore (each level's own value is the baseline).</summary>
    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E2_ResourceRestore()
    {
        float[] amounts = { 15f, 25f, 35f, 50f };
        var settings = new List<(string, string, ExperimentConfig)>();
        foreach (string level in LevelsAsBuilt.Select(l => l.level))
        {
            settings.Add(Baseline(level));
            settings.AddRange(Values(level, "energy_restore", amounts, a => new ExperimentConfig { EnergyRestore = a }));
            settings.AddRange(Values(level, "wake_restore", amounts, a => new ExperimentConfig { WakefulnessRestore = a }));
        }
        yield return Sweep("e2_resource_restore", settings);
    }

    /// <summary>Q3 on every level: minimum gap between a patient's requests (max = min + the level's spread).</summary>
    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E3_RequestInterval()
    {
        IEnumerable<(string, string, ExperimentConfig)> settings = LevelsAsBuilt.SelectMany(l =>
            Values(l.level, "min_interval", WithBaseline(IntervalSweep, l.minInterval),
                m => new ExperimentConfig { MinRequestInterval = m, MaxRequestInterval = m + l.intervalSpread }));
        yield return Sweep("e3_request_interval", settings);
    }

    /// <summary>Q4 on every level: how long a request lasts before it expires.</summary>
    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E4_Deadline()
    {
        IEnumerable<(string, string, ExperimentConfig)> settings = LevelsAsBuilt.SelectMany(l =>
            Values(l.level, "deadline", WithBaseline(DeadlineSweep, l.deadline), d => new ExperimentConfig { RequestDuration = d }));
        yield return Sweep("e4_deadline", settings);
    }

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E5_MaxSimultaneousRequests()
    {
        var settings = new List<(string, string, ExperimentConfig)> { Baseline("Easy"), Baseline("Medium"), Baseline("Hard") };
        settings.AddRange(Values("Easy", "max_concurrent", new[] { 1, 2, 3 }, n => new ExperimentConfig { MaxSimultaneousRequests = n }));
        settings.AddRange(Values("Medium", "max_concurrent", new[] { 1, 2, 3, 4, 5 }, n => new ExperimentConfig { MaxSimultaneousRequests = n }));
        settings.AddRange(Values("Hard", "max_concurrent", new[] { 2, 3, 4, 5, 6 }, n => new ExperimentConfig { MaxSimultaneousRequests = n }));
        yield return Sweep("e5_max_concurrent", settings);
    }

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E6a_ExpiryPenalty()
    {
        yield return Sweep("e6a_expiry_penalty", Values(BalancingLevel, "expiry_penalty", new[] { 5f, 10f, MediumExpiryPenalty, 15f, 20f },
            p => new ExperimentConfig { ExpiryPenalty = p, RequestDuration = Q6Deadline }));
    }

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator E6b_WrongTreatmentPenalty()
    {
        yield return Sweep("e6b_wrong_penalty", Values(BalancingLevel, "wrong_penalty", new[] { 0f, 2f, 5f, 10f, 15f },
            p => new ExperimentConfig { WrongTreatmentPenalty = p, WrongItemChance = ImperfectWrongItemChance }));
    }

    /// <summary>
    /// The expiry-penalty sweep needs requests to actually expire, which the bots rarely let happen at Medium's
    /// 90 s deadline. Experiment 4 showed 60 s is where they do (3-8 per shift) while shifts stay survivable
    /// (at 45 s and below the simple bot is always dismissed), so the sweep runs at 60 s.
    /// </summary>
    private const float Q6Deadline = 60f;
}
#endif
