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
[System.Serializable]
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
    /// <summary>Who ran out of hunger or wakefulness in co-op ("Player 2", "You (Player 1)"); null in single-player.</summary>
    public string FailedBy;
}

[System.Serializable]
public class NonNPCInteractionCounter
{
    public int TimesEnergyRefilled = 0;
    public int TimesWakefulnessRefilled = 0;
    public int TimeWentToCloset = 0;

    public NonNPCInteractionCounter()
    {
        Reset();
    }

    public void Reset()
    {
        TimesEnergyRefilled = 0;
        TimesWakefulnessRefilled = 0;
        TimeWentToCloset = 0;
    }

    public void IncrementEnergyRefill()
    {
        TimesEnergyRefilled++;
    }

    public void IncrementWakefulnessRefill()
    {
        TimesWakefulnessRefilled++;
    }

    public void IncrementWentToCloset()
    {
        TimeWentToCloset++;
    }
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

    // Never null: a level started without BeginLevel (editor play on a level scene, tests) still counts.
    public static NonNPCInteractionCounter nonNPCInteractions { get; private set; } = new NonNPCInteractionCounter();

    public static string username { get; set; } = "Player";

    public static void BeginLevel(string sceneName)
    {
        LastLevelScene = sceneName;
        LastResult = null;
        nonNPCInteractions = new NonNPCInteractionCounter();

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
        nonNPCInteractions = new NonNPCInteractionCounter();
    }
}
