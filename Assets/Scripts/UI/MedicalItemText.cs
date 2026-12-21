using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Player-facing text built from the level's treatment rules (no hard-coded treatments).</summary>
public static class MedicalItemText
{
    public const string TreatsPrefix = "Treats: ";

    /// <summary>
    /// "Treats: Headache, Fever" from the treatment registry built from the level's patient JSON.
    /// With onlyThese, only those symptoms are named (the cabinet passes the admitted patients' symptoms).
    /// </summary>
    public static string TreatsLine(MedicalItemData item, TreatmentRegistry registry, ICollection<SymptomData> onlyThese = null)
    {
        var sb = new StringBuilder(TreatsPrefix);
        bool any = false;

        if (item != null && registry != null)
        {
            foreach (SymptomData symptom in registry.GetTreatableSymptoms(item))
            {
                if (symptom == null || (onlyThese != null && !onlyThese.Contains(symptom)))
                    continue;

                if (any)
                    sb.Append(", ");

                sb.Append(symptom.DisplayName);
                any = true;
            }
        }

        if (!any)
            sb.Append("nothing");

        return sb.ToString();
    }

    /// <summary>"Severity: 2 — Moderate".</summary>
    public static string SeverityLine(int severity) =>
        $"Severity: {severity} — {PatientProfile.SeverityLabel(severity)}";

    private static readonly Color[] SeverityColors =
    {
        new Color(0.45f, 0.85f, 0.50f, 1f),  // 1 mild
        new Color(1.00f, 0.75f, 0.20f, 1f),  // 2 moderate
        new Color(1.00f, 0.35f, 0.30f, 1f),  // 3 severe
    };

    /// <summary>The colour every screen uses for a severity (clamped to 1-3).</summary>
    public static Color SeverityColor(int severity) => SeverityColors[Mathf.Clamp(severity, 1, 3) - 1];
}
