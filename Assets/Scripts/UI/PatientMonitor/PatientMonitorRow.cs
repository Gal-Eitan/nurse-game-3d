using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One entry in the Patient Monitor: who, where, what symptom and how severe, how urgent, how long left.
/// Never shows the treatment. Rows are pooled by PatientMonitorPanel and re-bound, not recreated.
/// </summary>
public class PatientMonitorRow : MonoBehaviour
{
    [Header("References (wired by the prefab)")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text roomText;
    [SerializeField] private TMP_Text symptomText;
    [SerializeField] private TMP_Text urgencyText;
    [SerializeField] private Image urgencyStrip;
    [SerializeField] private RectTransform timeFill;
    [SerializeField] private Image timeFillImage;
    [SerializeField] private TMP_Text timeText;

    [SerializeField] private string noTimeLimitText = "No limit";

    private int shownSeconds = int.MinValue;

    public BasePatient Patient { get; private set; }

    public void Bind(BasePatient patient)
    {
        Patient = patient;

        if (nameText != null) nameText.text = patient.PatientName;
        if (roomText != null) roomText.text = patient.RoomName;
        ShownSeverity = patient.HasActiveRequest ? PatientProfile.SeverityLabel(patient.CurrentSeverity) : "";
        if (symptomText != null) symptomText.text = SymptomLine(patient);

        RefreshUrgency();
        shownSeconds = int.MinValue;
        RefreshTime();
    }

    /// <summary>"Fever · Severe", the severity in the colour the inspection panel uses.</summary>
    private static string SymptomLine(BasePatient patient)
    {
        if (patient.CurrentSymptom == null)
            return "";

        string color = ColorUtility.ToHtmlStringRGB(MedicalItemText.SeverityColor(patient.CurrentSeverity));
        return $"{patient.CurrentSymptom.DisplayName}  <color=#{color}>· {PatientProfile.SeverityLabel(patient.CurrentSeverity)}</color>";
    }

    public void RefreshUrgency()
    {
        if (Patient == null)
            return;

        UrgencySettings settings = Patient.UrgencySettings;
        Color color = UrgencySettings.ColorFor(settings, Patient.Urgency);

        if (urgencyStrip != null) urgencyStrip.color = color;
        if (timeFillImage != null) timeFillImage.color = color;

        if (urgencyText != null)
        {
            urgencyText.text = UrgencySettings.LabelFor(settings, Patient.Urgency);
            urgencyText.color = color;
        }
    }

    /// <summary>Updates the remaining-time bar; text only changes once per whole second.</summary>
    public void RefreshTime()
    {
        if (Patient == null)
            return;

        if (timeFill != null)
            timeFill.anchorMax = new Vector2(Patient.RemainingFraction, timeFill.anchorMax.y);

        int seconds = Patient.HasDeadline ? Mathf.Max(0, Mathf.CeilToInt(Patient.RemainingTime)) : -1;

        if (seconds == shownSeconds || timeText == null)
            return;

        shownSeconds = seconds;
        timeText.text = seconds < 0 ? noTimeLimitText : $"{seconds / 60}:{seconds % 60:00}";
    }

    public string ShownName => nameText != null ? nameText.text : null;
    /// <summary>The symptom name without the severity or markup.</summary>
    public string ShownSymptom
    {
        get
        {
            if (symptomText == null) return null;
            string text = symptomText.text;
            int severityAt = text.IndexOf("  <color=", System.StringComparison.Ordinal);
            return severityAt < 0 ? text : text.Substring(0, severityAt);
        }
    }
    /// <summary>The severity label shown after the symptom ("Mild", "Moderate", "Severe").</summary>
    public string ShownSeverity { get; private set; }
    public string ShownUrgency => urgencyText != null ? urgencyText.text : null;
    public string ShownTime => timeText != null ? timeText.text : null;

    /// <summary>All visible text in the row (used by tests to verify no treatment is shown).</summary>
    public string AllText()
    {
        var sb = new System.Text.StringBuilder();
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            sb.Append(t.text).Append('\n');
        return sb.ToString();
    }
}
