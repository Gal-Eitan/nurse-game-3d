using TMPro;
using UnityEngine;

/// <summary>
/// Shows the existing ShiftTimer's remaining real-world time as MM:SS.
/// Updates only on ShiftTimer.SecondTick; changes colour as the shift nears its end.
/// </summary>
public class ShiftTimerView : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the ShiftTimer found in the scene.")]
    [SerializeField] private ShiftTimer timer;

    [Header("References (wired by the prefab)")]
    [SerializeField] private TMP_Text timeText;

    [Header("End-of-shift feedback (seconds remaining)")]
    [SerializeField, Min(0f)] private float warningAtOrBelow = 60f;
    [SerializeField, Min(0f)] private float criticalAtOrBelow = 30f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color warningColor = new Color(1f, 0.62f, 0.15f, 1f);
    [SerializeField] private Color criticalColor = new Color(1f, 0.32f, 0.25f, 1f);

    private bool started;

    public string ShownText => timeText != null ? timeText.text : null;

    private void OnEnable()
    {
        if (timer == null)
            timer = FindAnyObjectByType<ShiftTimer>();

        if (timer != null)
            timer.SecondTick += Show;

        // ShiftTimer parses its duration in Awake, so the first refresh waits for Start.
        if (started)
            Refresh();
    }

    private void Start()
    {
        started = true;

        if (timer == null)
            Debug.LogWarning($"{name}: no ShiftTimer in the scene.", this);

        Refresh();
    }

    private void OnDisable()
    {
        if (timer != null)
            timer.SecondTick -= Show;
    }

    private void Refresh()
    {
        Show(timer != null ? timer.RemainingSeconds : 0f);
    }

    public static string Format(float seconds)
    {
        int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }

    private void Show(float remainingSeconds)
    {
        if (timeText == null)
            return;

        timeText.text = Format(remainingSeconds);

        if (remainingSeconds <= criticalAtOrBelow)
            timeText.color = criticalColor;
        else if (remainingSeconds <= warningAtOrBelow)
            timeText.color = warningColor;
        else
            timeText.color = normalColor;
    }
}
