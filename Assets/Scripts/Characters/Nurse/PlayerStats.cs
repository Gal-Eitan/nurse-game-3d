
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
    [SerializeField, Min(0f)]
    private float energyDrainRate = 1f;

    [SerializeField, Min(0f)]
    private float wakeFulnessDrainRate = 1f;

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

        if (moveAction != null && moveAction.action != null)
        {
            Vector2 movement =
                moveAction.action.ReadValue<Vector2>();

            if (movement.sqrMagnitude > 0.0001f)
            {
                ChangeStat(Stat.Energy, -energyDrainRate * Time.deltaTime);
                ChangeStat(Stat.Wakefulness, -wakeFulnessDrainRate * Time.deltaTime);
            }
        }

        CheckGameOver();
    }


    // Restore energy by a percentage of the full bar
    public void RestoreEnergy(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        ChangeStat(Stat.Energy, amount);

        Debug.Log($"Restored {amount}% energy.");
    }

    // Restore wakefulness by a percentage of the full bar
    public void RestoreWakefulness(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        ChangeStat(Stat.Wakefulness, amount);

        Debug.Log($"Restored {amount}% wakefulness.");
    }

    /// <summary>Moves the nurse closer to dismissal by a percentage of the full bar.</summary>
    public void ApplyDismissalPenalty(float amount)
    {
        if (amount <= 0f || gameOverTriggered)
            return;

        ChangeStat(Stat.DistanceFromDismissal, -amount);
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
