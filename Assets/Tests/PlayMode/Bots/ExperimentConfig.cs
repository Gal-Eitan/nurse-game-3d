/// <summary>
/// Gameplay values one experiment run overrides. Null = keep the level's own value (the baseline).
/// Percentages are percentage points of the full bar.
/// </summary>
public class ExperimentConfig
{
    public int? Patients;
    public float? EnergyRestore;
    public float? WakefulnessRestore;
    public float? MinRequestInterval;
    public float? MaxRequestInterval;
    public float? RequestDuration;
    public int? MaxSimultaneousRequests;
    public float? ExpiryPenalty;
    public float? WrongTreatmentPenalty;

    /// <summary>Bot-side only: chance the bot takes a wrong item on purpose (imperfect player).</summary>
    public float WrongItemChance;

    public ExperimentConfig With(System.Action<ExperimentConfig> change)
    {
        var copy = (ExperimentConfig)MemberwiseClone();
        change(copy);
        return copy;
    }
}
