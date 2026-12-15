using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Toggleable list of every active patient request in the level (default key: R).
/// Reads PatientRequestTracker (patients stay the source of truth). Opening it never pauses
/// the game, changes the cursor or blocks movement/interaction.
/// Rows are pooled; ordering is rebuilt only when a request is added, removed or changes urgency.
/// </summary>
public class PatientMonitorPanel : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the PatientRequestTracker found in the scene.")]
    [SerializeField] private PatientRequestTracker tracker;

    [Header("Input (rebindable)")]
    [SerializeField] private InputAction toggleAction = new InputAction("TogglePatientMonitor", InputActionType.Button, "<Keyboard>/r");

    [Tooltip("Scrolls the list while the cursor is locked (mouse-look), so the monitor never needs the cursor.")]
    [SerializeField] private InputAction scrollAction = new InputAction("ScrollPatientMonitor", InputActionType.Value, "<Mouse>/scroll/y");

    [SerializeField] private bool startOpen = false;
    [SerializeField, Min(0f)] private float scrollPixelsPerNotch = 60f;

    [Header("References (wired by the prefab)")]
    [SerializeField] private GameObject window;
    [SerializeField] private RectTransform content;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private PatientMonitorRow rowPrefab;
    [SerializeField] private GameObject emptyState;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private TMP_Text hintText;

    [Header("Text")]
    [SerializeField] private string hintClosedFormat = "[{0}]  Patient Monitor  ({1})";
    [SerializeField] private string hintOpenFormat = "[{0}]  Close Patient Monitor";

    private readonly List<PatientMonitorRow> rows = new();
    private readonly List<BasePatient> sorted = new();
    private bool dirty = true;

    public bool IsOpen => window != null && window.activeSelf;
    public IReadOnlyList<BasePatient> SortedRequests => sorted;

    /// <summary>Active rows in display order (for tests and tooling).</summary>
    public IEnumerable<PatientMonitorRow> VisibleRows
    {
        get
        {
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].gameObject.activeSelf)
                    yield return rows[i];
        }
    }

    public int PooledRowCount => rows.Count;

    private void Awake()
    {
        if (window != null)
            window.SetActive(startOpen);
    }

    private void OnEnable()
    {
        if (tracker == null)
            tracker = FindAnyObjectByType<PatientRequestTracker>();

        if (tracker != null)
        {
            tracker.RequestAdded += OnRequestsChanged;
            tracker.RequestUpdated += OnRequestsChanged;
            tracker.RequestRemoved += OnRequestRemoved;
        }

        // Event-driven: fires when the key is processed, independent of frame timing.
        toggleAction.performed += OnTogglePerformed;
        toggleAction.Enable();
        scrollAction.Enable();
        dirty = true;
    }

    private void OnDisable()
    {
        if (tracker != null)
        {
            tracker.RequestAdded -= OnRequestsChanged;
            tracker.RequestUpdated -= OnRequestsChanged;
            tracker.RequestRemoved -= OnRequestRemoved;
        }

        toggleAction.performed -= OnTogglePerformed;
        toggleAction.Disable();
        scrollAction.Disable();
    }

    private void OnTogglePerformed(InputAction.CallbackContext _) => Toggle();

    private void OnDestroy()
    {
        toggleAction.Dispose();
        scrollAction.Dispose();
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        // Remaining time changes continuously, so bars refresh per frame - only while visible.
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].gameObject.activeSelf)
                rows[i].RefreshTime();

        // With the cursor unlocked the ScrollRect handles the wheel itself.
        if (Cursor.lockState == CursorLockMode.Locked)
            ScrollBy(scrollAction.ReadValue<float>());
    }

    private void LateUpdate()
    {
        // Several events can arrive in one frame; rebuild the order once.
        if (dirty)
            Rebuild();
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        if (window == null || window.activeSelf == open)
            return;

        window.SetActive(open);

        if (open)
            Rebuild();
        else
            UpdateHint();
    }

    private void OnRequestsChanged(BasePatient _) => dirty = true;
    private void OnRequestRemoved(BasePatient _, RequestEndReason __) => dirty = true;

    /// <summary>Re-sorts active requests and binds them to pooled rows. Public for tests.</summary>
    public void Rebuild()
    {
        dirty = false;
        sorted.Clear();

        if (tracker != null)
            sorted.AddRange(tracker.ActiveRequests);

        sorted.Sort(CompareByUrgency);

        while (rows.Count < sorted.Count && rowPrefab != null && content != null)
            rows.Add(Instantiate(rowPrefab, content));

        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < sorted.Count;
            PatientMonitorRow row = rows[i];

            if (used)
            {
                row.Bind(sorted[i]);
                row.transform.SetSiblingIndex(i);
            }

            if (row.gameObject.activeSelf != used)
                row.gameObject.SetActive(used);
        }

        if (emptyState != null)
            emptyState.SetActive(sorted.Count == 0);

        if (countText != null)
            countText.text = sorted.Count == 1 ? "1 patient" : $"{sorted.Count} patients";

        UpdateHint();
    }

    /// <summary>Most urgent first; ties broken by least time remaining (no deadline sorts last).</summary>
    public static int CompareByUrgency(BasePatient a, BasePatient b)
    {
        int byUrgency = b.Urgency.CompareTo(a.Urgency);
        if (byUrgency != 0)
            return byUrgency;

        float ta = a.HasDeadline ? a.RemainingTime : float.MaxValue;
        float tb = b.HasDeadline ? b.RemainingTime : float.MaxValue;
        int byTime = ta.CompareTo(tb);
        if (byTime != 0)
            return byTime;

        return string.CompareOrdinal(a.PatientName, b.PatientName);
    }

    private void UpdateHint()
    {
        if (hintText == null)
            return;

        // Name the physical key from its path ("R", "F2"). GetBindingDisplayString would use the active
        // keyboard layout (e.g. Hebrew "ר"), which the HUD font can't render.
        string key = toggleAction.bindings.Count > 0
            ? InputControlPath.ToHumanReadableString(toggleAction.bindings[0].effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice)
            : "?";

        hintText.text = IsOpen
            ? string.Format(hintOpenFormat, key)
            : string.Format(hintClosedFormat, key, sorted.Count);
    }

    private void ScrollBy(float wheel)
    {
        if (Mathf.Approximately(wheel, 0f) || scrollRect == null || scrollRect.content == null || scrollRect.viewport == null)
            return;

        float overflow = scrollRect.content.rect.height - scrollRect.viewport.rect.height;
        if (overflow <= 0f)
            return;

        // Mouse wheel reports ~120 per notch on Windows; normalise to notches.
        float notches = Mathf.Sign(wheel) * Mathf.Max(1f, Mathf.Abs(wheel) / 120f);
        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
            scrollRect.verticalNormalizedPosition + notches * scrollPixelsPerNotch / overflow);
    }
}
