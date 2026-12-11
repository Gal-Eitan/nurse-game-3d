using UnityEngine;

public enum ShiftOutcome
{
    Completed,
    Failed
}

/// <summary>Why a shift ended. Failed shifts name the stat that ran out.</summary>
public enum ShiftEndReason
{
    ShiftTimeUp,
    Dismissed,      // Shift Penalty reached 100%
    TooHungry,      // Hunger (Energy) reached 0
    FellAsleep      // Wakefulness reached 0
}

/// <summary>Summary of a finished shift, shown on the victory / game over screens.</summary>
public class ShiftResult
{
    public string LevelScene;
    public string LevelTitle;
    public ShiftOutcome Outcome;
    public ShiftEndReason Reason;
    public int PatientsTreated;
    public int RequestsExpired;
    public int WrongTreatments;
    public float FinalShiftPenalty;   // 0-100, as shown on the HUD
    public float FinalHunger;
    public float FinalWakefulness;
    public float SecondsRemaining;
}

/// <summary>
/// Carries the last played level and its result across scene loads (level -> end screen -> retry).
/// Static on purpose: the only state that must survive SceneManager.LoadScene, and it holds no
/// references to scene objects.
/// </summary>
public static class ShiftSession
{
    public static string LastLevelScene { get; private set; }
    public static ShiftResult LastResult { get; private set; }

    public static void BeginLevel(string sceneName)
    {
        LastLevelScene = sceneName;
        LastResult = null;
    }

    public static void Finish(ShiftResult result)
    {
        LastResult = result;
        if (!string.IsNullOrEmpty(result.LevelScene))
            LastLevelScene = result.LevelScene;
    }

    /// <summary>Clears state between editor play sessions (domain reload may be disabled).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        LastLevelScene = null;
        LastResult = null;
    }
}
