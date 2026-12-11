using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Presents one PlayerStats value as a labelled horizontal bar with a percentage.
/// Pure presentation: listens to PlayerStats.StatChanged and never changes gameplay state.
/// </summary>
public class ResourceBarView : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the PlayerStats found in the scene.")]
    [SerializeField] private PlayerStats stats;
    [SerializeField] private PlayerStats.Stat stat;

    [Tooltip("Show (100 - value). Used by Shift Penalty, which fills up as the nurse nears dismissal.")]
    [SerializeField] private bool invertDisplay;

    [Header("Danger feedback")]
    [Tooltip("Danger is shown when the underlying stat value is at or below this (0-100).")]
    [SerializeField, Range(0f, 100f)] private float dangerAtOrBelow = 25f;
    [SerializeField] private Color valueColor = Color.white;
    [SerializeField] private Color dangerColor = new Color(1f, 0.32f, 0.25f, 1f);

    [Header("References (wired by the prefab)")]
    [SerializeField] private RectTransform fill;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Graphic trackOutline;
    [SerializeField] private GameObject dangerBadge;

    private int shownPercent = -1;
    private bool shownDanger;
    private bool started;

    public PlayerStats.Stat Stat => stat;
    public int ShownPercent => shownPercent;
    public bool IsDangerShown => shownDanger;

    private void OnEnable()
    {
        if (stats == null)
            stats = FindAnyObjectByType<PlayerStats>();

        if (stats != null)
            stats.StatChanged += OnStatChanged;

        // PlayerStats initialises in Awake, so the first refresh waits for Start.
        if (started)
            Refresh();
    }

    private void Start()
    {
        started = true;

        if (stats == null)
            Debug.LogWarning($"{name}: no PlayerStats in the scene; bar will stay empty.", this);

        Refresh();
    }

    private void OnDisable()
    {
        if (stats != null)
            stats.StatChanged -= OnStatChanged;
    }

    private void OnStatChanged(PlayerStats.Stat changed, float value)
    {
        if (changed == stat)
            Show(value);
    }

    private void Refresh()
    {
        Show(stats != null ? stats.GetValue(stat) : 0f);
    }

    private void Show(float value)
    {
        float displayed = invertDisplay ? PlayerStats.MaxValue - value : value;
        float fraction = Mathf.Clamp01(displayed / PlayerStats.MaxValue);

        if (fill != null)
            fill.anchorMax = new Vector2(fraction, fill.anchorMax.y);

        int percent = Mathf.RoundToInt(fraction * 100f);
        bool danger = value <= dangerAtOrBelow;

        if (percent == shownPercent && danger == shownDanger)
            return;

        shownPercent = percent;
        shownDanger = danger;

        if (valueText != null)
        {
            valueText.text = percent + "%";
            valueText.color = danger ? dangerColor : valueColor;
            valueText.fontStyle = danger ? FontStyles.Bold : FontStyles.Normal;
        }

        if (trackOutline != null)
            trackOutline.color = danger ? dangerColor : new Color(1f, 1f, 1f, 0.15f);

        if (dangerBadge != null)
            dangerBadge.SetActive(danger);
    }
}
