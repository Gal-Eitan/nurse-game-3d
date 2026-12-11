using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One entry in the Patient Monitor: who, where, what symptom, how urgent, how long left.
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
        if (symptomText != null) symptomText.text = patient.CurrentSymptom != null ? patient.CurrentSymptom.DisplayName : "";

        RefreshUrgency();
        shownSeconds = int.MinValue;
        RefreshTime();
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
    public string ShownSymptom => symptomText != null ? symptomText.text : null;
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
