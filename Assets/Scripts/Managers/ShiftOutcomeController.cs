using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ends a shift: ShiftTimer.onShiftEnd -> victory screen, PlayerStats.onGameOver -> game over screen.
/// Counts outcomes from PatientRequestTracker, records a ShiftResult in ShiftSession, briefly freezes
/// the level so the moment registers, then loads the end screen. Lives on LevelSystems.
/// </summary>
public class ShiftOutcomeController : MonoBehaviour
{
    [Header("Sources (found in the scene when empty)")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private ShiftTimer shiftTimer;
    [SerializeField] private PatientRequestTracker tracker;
    [SerializeField] private GameLevels levels;

    [Header("End screens (must be in Build Settings)")]
    [SerializeField] private string victoryScene = "VictoryScreen";
    [SerializeField] private string gameOverScene = "GameOverScreen";

    [Tooltip("Real-time pause before the end screen loads.")]
    [SerializeField, Min(0f)] private float delayBeforeEndScreen = 1.25f;

    public event Action<VendingMachine> VendingMachineUsed;
    public event Action ClosetUsed;

    private int correctTreatments, expiredTreatments, wrongTreatments;
    private bool ended;

    public bool HasEnded => ended;
    public ShiftResult Result { get; private set; }

    private void Awake()
    {
        if (playerStats == null) playerStats = FindAnyObjectByType<PlayerStats>();
        if (shiftTimer == null) shiftTimer = FindAnyObjectByType<ShiftTimer>();
        if (tracker == null) tracker = FindAnyObjectByType<PatientRequestTracker>();
    }

    private void Start()
    {
        ShiftSession.BeginLevel(SceneManager.GetActiveScene().name);
    }

    private void OnEnable()
    {
        if (shiftTimer != null) shiftTimer.onShiftEnd.AddListener(OnShiftTimeUp);
        if (playerStats != null) playerStats.onGameOver.AddListener(OnGameOver);

        if (tracker != null)
        {
            tracker.RequestRemoved += OnRequestRemoved;
            tracker.TreatmentRejected += OnTreatmentRejected;
        }

    }

    private void OnDisable()
    {
        if (shiftTimer != null) shiftTimer.onShiftEnd.RemoveListener(OnShiftTimeUp);
        if (playerStats != null) playerStats.onGameOver.RemoveListener(OnGameOver);

        if (tracker != null)
        {
            tracker.RequestRemoved -= OnRequestRemoved;
            tracker.TreatmentRejected -= OnTreatmentRejected;
        }
    }

    private void OnRequestRemoved(BasePatient _, RequestEndReason reason)
    {
        if (reason == RequestEndReason.Treated) correctTreatments++;
        else if (reason == RequestEndReason.Expired) expiredTreatments++;
    }

    private void OnTreatmentRejected(BasePatient _, ItemData item)
    {
        if (item != null) wrongTreatments++; // empty-handed attempts aren't wrong treatments
    }




    /// <summary>
    /// When set, the shift timer and game-over signals go here instead of ending the shift directly, so a
    /// co-op session can decide for both players and then call End on each of them.
    /// </summary>
    public Action<ShiftOutcome, ShiftEndReason> EndOverride { get; set; }

    /// <summary>Set before End in co-op: who ran out of hunger or wakefulness (shown on the game over screen).</summary>
    public string FailedBy { get; set; }

    private void OnShiftTimeUp() => RequestEnd(ShiftOutcome.Completed, ShiftEndReason.ShiftTimeUp);

    private void OnGameOver() => RequestEnd(ShiftOutcome.Failed, FailureReason());

    private void RequestEnd(ShiftOutcome outcome, ShiftEndReason reason)
    {
        if (EndOverride != null) EndOverride(outcome, reason);
        else End(outcome, reason);
    }

    private ShiftEndReason FailureReason()
    {
        if (playerStats == null) return ShiftEndReason.Dismissed;
        if (playerStats.GetValue(PlayerStats.Stat.DistanceFromDismissal) <= 0f) return ShiftEndReason.Dismissed;
        if (playerStats.GetValue(PlayerStats.Stat.Energy) <= 0f) return ShiftEndReason.TooHungry;
        return ShiftEndReason.FellAsleep;
    }

    /// <summary>Ends the shift once. Public so designers/tests can trigger it.</summary>
    public void End(ShiftOutcome outcome, ShiftEndReason reason)
    {
        if (ended)
            return;

        ended = true;

        string scene = SceneManager.GetActiveScene().name;
        GameLevels.Level level = levels != null ? levels.Find(scene) : null;

        Result = new ShiftResult
        {
            LevelScene = scene,
            LevelTitle = level != null ? level.title : scene,
            Outcome = outcome,
            Reason = reason,
            PatientsTreated = correctTreatments,
            RequestsExpired = expiredTreatments,
            WrongTreatments = wrongTreatments,
            FinalShiftPenalty = playerStats != null ? PlayerStats.MaxValue - playerStats.GetValue(PlayerStats.Stat.DistanceFromDismissal) : 0f,
            FinalHunger = playerStats != null ? playerStats.GetValue(PlayerStats.Stat.Energy) : 0f,
            FinalWakefulness = playerStats != null ? playerStats.GetValue(PlayerStats.Stat.Wakefulness) : 0f,
            SecondsRemaining = shiftTimer != null ? shiftTimer.RemainingSeconds : 0f,
            FailedBy = FailedBy,
        };

        ShiftSession.Finish(Result);
        UnityCloudManager.SaveLevelResultToCloud(ShiftSession.LastResult, ShiftSession.nonNPCInteractions);
        StartCoroutine(LoadEndScreen(outcome == ShiftOutcome.Completed ? victoryScene : gameOverScene));
    }

    private IEnumerator LoadEndScreen(string sceneName)
    {
        Time.timeScale = 0f; // freeze patients, timers and drain while the moment registers

        if (delayBeforeEndScreen > 0f)
            yield return new WaitForSecondsRealtime(delayBeforeEndScreen);

        Time.timeScale = 1f;

        if (Application.CanStreamedLevelBeLoaded(sceneName))
            SceneManager.LoadScene(sceneName);
        else
            Debug.LogError($"ShiftOutcomeController: '{sceneName}' is not in Build Settings.");
    }
}
