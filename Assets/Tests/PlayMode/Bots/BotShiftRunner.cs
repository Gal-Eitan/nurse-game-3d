#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays one whole shift with a bot: loads the level, applies the run's settings, starts a bot and a
/// statistics collector, waits for the normal end of the shift (victory or defeat) and returns the record.
/// Losing is a result, not an error. Missing levels or systems fail immediately (assertion); a stuck bot,
/// an unreachable target, the shift not ending in time or a penalty applied the wrong number of times is
/// recorded as Outcome = TechnicalFailure (with the reason in DefeatCause) so callers can fail the test
/// without losing the other runs' data.
/// The game runs faster than real time (Time.timeScale); all gameplay timing is in game time.
/// </summary>
public static class BotShiftRunner
{
    public const float DefaultSpeedUp = 12f;
    public const string TechnicalFailure = "TechnicalFailure";
    // A run fails as "didn't end in time" only if the game itself misbehaves: the shift goes on past its
    // length (in game time), or game time stops advancing. A slow frame rate just makes the run take longer.
    private const float GameTimeMarginSeconds = 30f;
    private const float StalledRealSeconds = 60f;

    public static IEnumerator Run(string level, Func<IBotStrategy> makeStrategy, ExperimentConfig config, int seed,
        string experiment, string setting, Action<ShiftRecord> done, float speedUp = DefaultSpeedUp)
    {
        config ??= new ExperimentConfig();
        UnityEngine.Random.InitState(seed);
        Time.timeScale = 1f;

        AsyncOperation load = EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{level}.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        Assert.IsNotNull(load, $"{level} could not be loaded");
        while (!load.isDone)
            yield return null;
        yield return null; // let Awake/Start run

        var nurse = UnityEngine.Object.FindAnyObjectByType<NurseFPSController>();
        var timer = UnityEngine.Object.FindAnyObjectByType<ShiftTimer>();
        Assert.IsNotNull(nurse, "no nurse in " + level);
        Assert.IsNotNull(timer, "no shift timer in " + level);
        Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<PatientRequestTracker>(), "no request tracker in " + level);
        Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<PlayerStats>(), "no player stats in " + level);

        LevelConfigurator.Apply(level, config);
        if (!timer.IsRunning)
            timer.StartTimer();

        IBotStrategy strategy = makeStrategy();
        var record = new ShiftRecord { Experiment = experiment, Level = level, Bot = strategy.Name, Setting = setting, Seed = seed, Config = config };
        var host = new GameObject("Playtest Bot");
        var collector = host.AddComponent<ShiftStatsCollector>();
        var input = host.AddComponent<BotInput>();
        var bot = host.AddComponent<BotController>();
        collector.Begin(record);
        FocusGameView();
        Cursor.lockState = CursorLockMode.Locked;
        bot.Begin(strategy, nurse, input, seed, config.WrongItemChance);

        int savedVSync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0;
        Time.timeScale = speedUp;
        float gameDeadline = Time.time + timer.TotalSeconds + GameTimeMarginSeconds;
        float lastGameTime = Time.time, lastAdvanceReal = Time.realtimeSinceStartup;
        try
        {
            while (!collector.Finished && bot.Failure == null && Time.time < gameDeadline)
            {
                // The end screen briefly freezes time; keep our speed up until then.
                if (!collector.Finished && Time.timeScale > 0f && Time.timeScale != speedUp)
                    Time.timeScale = speedUp;
                yield return null;

                if (Time.time > lastGameTime)
                {
                    lastGameTime = Time.time;
                    lastAdvanceReal = Time.realtimeSinceStartup;
                }
                else if (Time.realtimeSinceStartup - lastAdvanceReal > StalledRealSeconds)
                {
                    break; // game time has stopped: reported as not ending below
                }
            }
        }
        finally
        {
            QualitySettings.vSyncCount = savedVSync;
        }

        record.IdleSeconds = bot.IdleSeconds;
        record.RestoringSeconds = bot.RestoringSeconds;
        record.Distance = bot.DistanceTravelled;
        record.DeliberateWrongPicks = bot.DeliberateWrongPicks;
        string failure = bot.Failure;
        bot.Halt();
        UnityEngine.Object.Destroy(host);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;

        bool expiryPenalised = !config.ExpiryPenalty.HasValue || config.ExpiryPenalty.Value > 0f;
        bool wrongPenalised = config.WrongTreatmentPenalty.HasValue && config.WrongTreatmentPenalty.Value > 0f;
        string problem = failure ??
            (!collector.Finished ? "the shift didn't end in time"
            : expiryPenalised && record.Expired - record.ExpiredAfterGameOver != record.PenaltyEventsExpired ? "expiry penalty not applied exactly once per expired request"
            // A wrong item either kills the patient (death penalty) or costs the survival penalty.
            : wrongPenalised && record.WrongTreatments - record.Deaths != record.PenaltyEventsWrong ? "wrong-treatment penalty not applied exactly once per wrong item"
            : null);
        if (problem != null)
        {
            record.Outcome = TechnicalFailure;
            record.DefeatCause = problem;
        }

        done(record);
    }

    /// <summary>
    /// The editor releases the cursor lock while another editor window (e.g. the Test Runner) has focus,
    /// and the nurse only moves and looks while the cursor is locked: focus the Game view, as a player
    /// clicking into the game would.
    /// </summary>
    internal static void FocusGameView()
    {
        Type gameView = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gameView != null)
            UnityEditor.EditorWindow.GetWindow(gameView, false, null, true);
    }
}
#endif
