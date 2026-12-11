using UnityEngine;

public enum UrgencyLevel
{
    Stable,
    Moderate,
    Urgent,
    Critical
}

/// <summary>
/// Maps the fraction of a request's deadline that remains to an urgency level,
/// and gives each level a colour and a text label (so urgency is never colour-only).
/// </summary>
[CreateAssetMenu(fileName = "UrgencySettings", menuName = "Hospital/Urgency Settings")]
public class UrgencySettings : ScriptableObject
{
    public const float DefaultModerateAtOrBelow = 0.60f;
    public const float DefaultUrgentAtOrBelow = 0.35f;
    public const float DefaultCriticalAtOrBelow = 0.15f;

    private static readonly string[] DefaultLabels = { "Stable", "Moderate", "Urgent", "Critical" };

    private static readonly Color[] DefaultColors =
    {
        new Color(0.27f, 0.78f, 0.38f, 1f), // green
        new Color(0.98f, 0.85f, 0.20f, 1f), // yellow
        new Color(1.00f, 0.55f, 0.12f, 1f), // orange
        new Color(0.92f, 0.22f, 0.22f, 1f), // red
    };

    [Header("Thresholds (fraction of request time remaining)")]
    [SerializeField, Range(0f, 1f)] private float moderateAtOrBelow = DefaultModerateAtOrBelow;
    [SerializeField, Range(0f, 1f)] private float urgentAtOrBelow = DefaultUrgentAtOrBelow;
    [SerializeField, Range(0f, 1f)] private float criticalAtOrBelow = DefaultCriticalAtOrBelow;

    [Header("Presentation (Stable, Moderate, Urgent, Critical)")]
    [SerializeField] private string[] labels = (string[])DefaultLabels.Clone();
    [SerializeField] private Color[] colors = (Color[])DefaultColors.Clone();

    public UrgencyLevel Evaluate(float fractionRemaining)
    {
        return Evaluate(fractionRemaining, moderateAtOrBelow, urgentAtOrBelow, criticalAtOrBelow);
    }

    public static UrgencyLevel Evaluate(float fraction, float moderate, float urgent, float critical)
    {
        if (fraction <= critical) return UrgencyLevel.Critical;
        if (fraction <= urgent) return UrgencyLevel.Urgent;
        if (fraction <= moderate) return UrgencyLevel.Moderate;
        return UrgencyLevel.Stable;
    }

    public string GetLabel(UrgencyLevel level)
    {
        int i = (int)level;
        return labels != null && i < labels.Length && !string.IsNullOrEmpty(labels[i]) ? labels[i] : DefaultLabels[i];
    }

    public Color GetColor(UrgencyLevel level)
    {
        int i = (int)level;
        return colors != null && i < colors.Length ? colors[i] : DefaultColors[i];
    }

    // Null-safe helpers so callers work without an asset assigned.
    public static UrgencyLevel Evaluate(UrgencySettings settings, float fraction) =>
        settings != null ? settings.Evaluate(fraction)
                         : Evaluate(fraction, DefaultModerateAtOrBelow, DefaultUrgentAtOrBelow, DefaultCriticalAtOrBelow);

    public static string LabelFor(UrgencySettings settings, UrgencyLevel level) =>
        settings != null ? settings.GetLabel(level) : DefaultLabels[(int)level];

    public static Color ColorFor(UrgencySettings settings, UrgencyLevel level) =>
        settings != null ? settings.GetColor(level) : DefaultColors[(int)level];

    private void OnValidate()
    {
        // Keep thresholds ordered: critical <= urgent <= moderate.
        urgentAtOrBelow = Mathf.Max(urgentAtOrBelow, criticalAtOrBelow);
        moderateAtOrBelow = Mathf.Max(moderateAtOrBelow, urgentAtOrBelow);
    }
}
