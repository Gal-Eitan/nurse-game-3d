using System.Text;

/// <summary>Player-facing text built from the level's treatment rules (no hard-coded treatments).</summary>
public static class MedicalItemText
{
    public const string TreatsPrefix = "Treats: ";

    /// <summary>"Treats: Headache, Fever" from the treatment registry built from the level's patient JSON.</summary>
    public static string TreatsLine(MedicalItemData item, TreatmentRegistry registry)
    {
        var sb = new StringBuilder(TreatsPrefix);
        bool any = false;

        if (item != null && registry != null)
        {
            foreach (SymptomData symptom in registry.GetTreatableSymptoms(item))
            {
                if (symptom == null)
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
}
