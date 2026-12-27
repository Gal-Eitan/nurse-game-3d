
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

public class PlayerStats : MonoBehaviour
{
    public enum Stat
    {
        Energy,
        Wakefulness,
        DistanceFromDismissal
    }

    public const float MaxValue = 100f;

    [Header("Legacy UI Bars (optional; width-scaled like the 2D version)")]
    [SerializeField] private List<GameObject> emptyBars;

    [SerializeField] private GameObject EnergyBar;
    [SerializeField] private GameObject DistanceFromDissmisalBar;
    [SerializeField] private GameObject WakefulnessBar;

    [Header("Initial Stats")]
    [SerializeField, Range(0f, 100f)]
    private float Energy_initial_percent = 100f;

    [SerializeField, Range(0f, 100f)]
    private float Wakefulness_initial_percent = 100f;

    [SerializeField, Range(0f, 100f)]
    private float DistanceFromDissmisal_initial_percent = 100f;

    [Header("Drain Rates")]
    [Tooltip("Energy (shown as Hunger) lost per second while the nurse is moving.")]
    [SerializeField, Min(0f)]
    private float energyDrainRate = 1f;

    [Tooltip("Energy drains this many times faster while sprinting.")]
    [SerializeField, Min(1f)]
    private float sprintEnergyDrainMultiplier = 1.5f;

    [Tooltip("Wakefulness lost per second of shift time, whether or not the nurse moves.")]
    [SerializeField, Min(0f)]
    private float wakeFulnessDrainRate = 1f;

    [Tooltip("Wakefulness only drains while the shift clock runs (e.g. not during the tutorial's explanations), " +
             "or once StartWakefulnessDrain has been called.")]
    [SerializeField] private bool wakefulnessDrainsOnlyDuringShift = true;

    private bool wakefulnessDrainStarted;

    /// <summary>True while wakefulness is draining (the shift clock runs, or the drain was started early).</summary>
    public bool WakefulnessDraining =>
        !wakefulnessDrainsOnlyDuringShift || wakefulnessDrainStarted || shiftTimer == null || shiftTimer.IsRunning;

    /// <summary>
    /// Starts the wakefulness drain before the shift clock does, and keeps it on from then on
    /// (the tutorial starts it when it sends the player to the vending machines).
    /// </summary>
    public void StartWakefulnessDrain() => wakefulnessDrainStarted = true;

    [Header("Sources (found in the scene when empty)")]
    [SerializeField] private ShiftTimer shiftTimer;
    [SerializeField] private NurseFPSController nurse;

    [Header("Input")]
    [SerializeField]
    private InputActionReference moveAction;

    [Header("Game Over")]
    public UnityEvent onGameOver;

    private bool gameOverTriggered = false;

    private const float BAR_HEIGHT = 20f;

    [SerializeField]
    private float full_bar_width = 200f;

    private readonly float[] values = new float[3];

    /// <summary>Raised whenever a stat value actually changes. Values are 0-100.</summary>
    public event Action<Stat, float> StatChanged;

    /// <summary>Raised when Shift Penalty is applied, with its cause and the amount actually applied.</summary>
    public event Action<PenaltyCause, float> PenaltyApplied;

    /// <summary>Raised when energy or wakefulness is restored, with the amount actually gained.</summary>
    public event Action<Stat, float> ResourceRestored;

    public bool IsGameOver => gameOverTriggered;

    public float GetValue(Stat stat) => values[(int)stat];

    private void Awake()
    {
        values[(int)Stat.Energy] = Energy_initial_percent;
        values[(int)Stat.Wakefulness] = Wakefulness_initial_percent;
        values[(int)Stat.DistanceFromDismissal] = DistanceFromDissmisal_initial_percent;
    }

    private void OnEnable()
    {
        if (moveAction != null && moveAction.action != null)
            moveAction.action.Enable();
    }

    private void Start()
    {
        if (shiftTimer == null) shiftTimer = FindAnyObjectByType<ShiftTimer>();
        if (nurse == null) nurse = FindAnyObjectByType<NurseFPSController>();

        if (emptyBars != null)
        {
            emptyBars.ForEach(b =>
                setSize(b, full_bar_width, BAR_HEIGHT));
        }

        RefreshLegacyBar(Stat.Energy);
        RefreshLegacyBar(Stat.Wakefulness);
        RefreshLegacyBar(Stat.DistanceFromDismissal);
    }


    private void Update()
    {
        if (gameOverTriggered)
            return;

        // Wakefulness: every second of the shift.
        if (WakefulnessDraining)
            ChangeStat(Stat.Wakefulness, -wakeFulnessDrainRate * Time.deltaTime);

        // Energy: only while moving, faster while sprinting.
        if (moveAction != null && moveAction.action != null)
        {
            Vector2 movement =
                moveAction.action.ReadValue<Vector2>();

            if (movement.sqrMagnitude > 0.0001f)
            {
                float multiplier = nurse != null && nurse.IsSprinting ? sprintEnergyDrainMultiplier : 1f;
                ChangeStat(Stat.Energy, -energyDrainRate * multiplier * Time.deltaTime);
            }
        }

        CheckGameOver();
    }


    // Restore energy by a percentage of the full bar
    public void RestoreEnergy(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        Restore(Stat.Energy, amount);

        Debug.Log($"Restored {amount}% energy.");
    }

    // Restore wakefulness by a percentage of the full bar
    public void RestoreWakefulness(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        Restore(Stat.Wakefulness, amount);

        Debug.Log($"Restored {amount}% wakefulness.");
    }

    private void Restore(Stat stat, float amount)
    {
        float before = GetValue(stat);
        ChangeStat(stat, amount);
        float gained = GetValue(stat) - before;

        if (gained > 0f)
            ResourceRestored?.Invoke(stat, gained);
    }

    /// <summary>Moves the nurse closer to dismissal by a percentage of the full bar.</summary>
    public void ApplyDismissalPenalty(float amount, PenaltyCause cause = PenaltyCause.Other)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        float before = GetValue(Stat.DistanceFromDismissal);
        ChangeStat(Stat.DistanceFromDismissal, -amount);
        float applied = before - GetValue(Stat.DistanceFromDismissal);

        if (applied > 0f)
            PenaltyApplied?.Invoke(cause, applied);

        CheckGameOver();
    }

    /// <summary>Moves the nurse away from dismissal (lowers the Shift Penalty) by a percentage of the full bar.</summary>
    public void ReduceShiftPenalty(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        Restore(Stat.DistanceFromDismissal, amount);
    }

    /// <summary>
    /// Sets the shared dismissal value (100 = no Shift Penalty) to follow another game instance in co-op.
    /// Raises StatChanged like any change, but no PenaltyApplied (the penalty was applied over there).
    /// </summary>
    public void SyncDistanceFromDismissal(float value)
    {
        if (gameOverTriggered)
            return;

        ChangeStat(Stat.DistanceFromDismissal, Mathf.Clamp(value, 0f, MaxValue) - GetValue(Stat.DistanceFromDismissal));
        CheckGameOver();
    }

    private void ChangeStat(Stat stat, float delta)
    {
        int i = (int)stat;
        float newValue = Mathf.Clamp(values[i] + delta, 0f, MaxValue);

        if (Mathf.Approximately(newValue, values[i]))
            return;

        values[i] = newValue;
        RefreshLegacyBar(stat);
        StatChanged?.Invoke(stat, newValue);
    }

    private GameObject LegacyBar(Stat stat)
    {
        switch (stat)
        {
            case Stat.Energy: return EnergyBar;
            case Stat.Wakefulness: return WakefulnessBar;
            default: return DistanceFromDissmisalBar;
        }
    }

    private void RefreshLegacyBar(Stat stat)
    {
        GameObject bar = LegacyBar(stat);

        if (bar != null)
            setSize(bar, full_bar_width * GetValue(stat) / MaxValue, BAR_HEIGHT);
    }

    private void setSize(GameObject bar, float width, float height)
    {
        if (bar == null)
            return;

        bar.GetComponent<RectTransform>().sizeDelta =
            new Vector2(width, height);
    }


    private void CheckGameOver()
    {
        if (gameOverTriggered)
            return;

        // Game over if any critical stat reaches zero
        if (GetValue(Stat.Energy) <= 0f ||
            GetValue(Stat.Wakefulness) <= 0f ||
            GetValue(Stat.DistanceFromDismissal) <= 0f)
        {
            TriggerGameOver();
        }
    }

    public void TriggerGameOver()
    {
        if (gameOverTriggered)
            return;

        gameOverTriggered = true;

        Debug.Log("Game Over! Player stats depleted.");

        onGameOver?.Invoke();
    }

}
