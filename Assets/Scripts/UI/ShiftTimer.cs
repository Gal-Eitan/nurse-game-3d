using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class ShiftTimer : MonoBehaviour
{
    [Header("Shift Settings")]
    [SerializeField] private string shiftDuration = "8:00";

    [Tooltip("In-game minutes per real-world second")]
    [SerializeField, Min(0.01f)]
    private float timeScale = 1f;

    [SerializeField] private bool startAutomatically = true;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Events")]
    public UnityEvent onShiftEnd;

    private float remainingMinutes;
    private float totalMinutes;
    private bool isRunning;
    private bool isInitialized;
    private int lastWholeSecond = -1;

    public bool IsRunning => isRunning;

    /// <summary>Real-world seconds left in the shift.</summary>
    public float RemainingSeconds => remainingMinutes / timeScale;

    /// <summary>Real-world length of the whole shift in seconds.</summary>
    public float TotalSeconds => totalMinutes / timeScale;

    /// <summary>Raised once per whole real-world second (and when the shift ends) with RemainingSeconds.</summary>
    public event System.Action<float> SecondTick;

    private void Awake()
    {
        string[] parts = shiftDuration.Split(':');

        if (parts.Length != 2 ||
            !int.TryParse(parts[0], out int hours) ||
            !int.TryParse(parts[1], out int minutes) ||
            hours < 0 || minutes < 0 || minutes >= 60)
        {
            Debug.LogError("Invalid shift duration! Use HH:MM.");
            enabled = false;
            return;
        }

        remainingMinutes = hours * 60f + minutes;
        totalMinutes = remainingMinutes;

        isInitialized = true;
        isRunning = startAutomatically && remainingMinutes > 0f;

        UpdateTimerDisplay();
    }

    private void Update()
    {
        if (!isRunning)
            return;

        remainingMinutes -= Time.deltaTime * timeScale;

        if (remainingMinutes <= 0f)
        {
            remainingMinutes = 0f;
            isRunning = false;

            UpdateTimerDisplay();
            RaiseSecondTick();

            Debug.Log("Shift ended! Invoking UnityEvent.");
            onShiftEnd?.Invoke();
            return;
        }

        UpdateTimerDisplay();
        RaiseSecondTick();
    }

    private void RaiseSecondTick()
    {
        int wholeSecond = Mathf.CeilToInt(RemainingSeconds);

        if (wholeSecond == lastWholeSecond)
            return;

        lastWholeSecond = wholeSecond;
        SecondTick?.Invoke(RemainingSeconds);
    }

    public void StartTimer()
    {
        if (!isInitialized || remainingMinutes <= 0f)
            return;

        isRunning = true;
        Debug.Log("Shift timer started!");
    }

    /// <summary>Sets the real-world seconds left (e.g. to follow another game instance's clock). Never ends the shift.</summary>
    public void SyncRemainingSeconds(float seconds)
    {
        if (!isInitialized)
            return;

        remainingMinutes = Mathf.Clamp(seconds * timeScale, 0.0001f, totalMinutes);
        UpdateTimerDisplay();
        RaiseSecondTick();
    }

    public void PauseTimer()
    {
        isRunning = false;
    }

    public void ResumeTimer()
    {
        StartTimer();
    }

    private void UpdateTimerDisplay()
    {
        if (timerText == null)
            return;

        int totalMinutes = Mathf.CeilToInt(remainingMinutes);

        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;

        timerText.text = $"{hours:00}:{minutes:00}";
    }
}