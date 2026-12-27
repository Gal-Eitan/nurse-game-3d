using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fills an end screen (victory / game over) from ShiftSession.LastResult. Presentation only.
/// Works when the scene is opened directly too (shows a neutral placeholder).
/// </summary>
public class ShiftResultsView : MonoBehaviour
{
    [Header("References (wired by the styler)")]
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private TMP_Text treatedValue;
    [SerializeField] private TMP_Text expiredValue;
    [SerializeField] private TMP_Text wrongValue;
    [SerializeField] private TMP_Text timeValue;
    [SerializeField] private RectTransform penaltyFill;
    [SerializeField] private RectTransform hungerFill;
    [SerializeField] private RectTransform wakefulnessFill;
    [SerializeField] private TMP_Text penaltyValue;
    [SerializeField] private TMP_Text hungerValue;
    [SerializeField] private TMP_Text wakefulnessValue;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private LevelManager levelManager;

    private void Start()
    {
        Show(ShiftSession.LastResult);
    }

    public static string ReasonText(ShiftResult r)
    {
        if (r == null) return "";

        string who = string.IsNullOrEmpty(r.FailedBy) ? "You" : r.FailedBy;
        switch (r.Reason)
        {
            case ShiftEndReason.Dismissed: return "Too many patients waited too long. You've been dismissed.";
            case ShiftEndReason.TooHungry: return who + " ran out of energy. Remember to eat between patients.";
            case ShiftEndReason.FellAsleep: return who + " fell asleep on the job. Coffee keeps you going.";
            default: return "You made it to the end of the night. Well done.";
        }
    }

    public void Show(ShiftResult r)
    {
        if (levelText != null) levelText.text = r != null ? r.LevelTitle : "";
        if (reasonText != null) reasonText.text = r != null ? ReasonText(r) : "Play a shift to see your results here.";

        Set(treatedValue, r != null ? r.PatientsTreated.ToString() : "-");
        Set(expiredValue, r != null ? r.RequestsExpired.ToString() : "-");
        Set(wrongValue, r != null ? r.WrongTreatments.ToString() : "-");
        Set(timeValue, r != null ? ShiftTimerView.Format(r.SecondsRemaining) : "-");

        Bar(penaltyFill, penaltyValue, r != null ? r.FinalShiftPenalty : 0f);
        Bar(hungerFill, hungerValue, r != null ? r.FinalHunger : 0f);
        Bar(wakefulnessFill, wakefulnessValue, r != null ? r.FinalWakefulness : 0f);

        if (nextLevelButton != null)
            nextLevelButton.gameObject.SetActive(r != null && r.Outcome == ShiftOutcome.Completed &&
                                                 levelManager != null && levelManager.HasNextLevel);
    }

    private static void Set(TMP_Text t, string value)
    {
        if (t != null) t.text = value;
    }

    private static void Bar(RectTransform fill, TMP_Text value, float percent)
    {
        float f = Mathf.Clamp01(percent / 100f);
        if (fill != null) fill.anchorMax = new Vector2(f, fill.anchorMax.y);
        if (value != null) value.text = Mathf.RoundToInt(f * 100f) + "%";
    }
}
