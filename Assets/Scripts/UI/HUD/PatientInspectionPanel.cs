using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shows a patient's condition when the nurse checks on them empty-handed: the symptom, its severity and
/// what the patient says. After a wrong treatment the patient survived, it reopens with a "try again" note.
/// It never shows or hints at a treatment. It doesn't pause the game or take the cursor; it closes on Esc,
/// on checking the same patient again, when the nurse walks away, or when the request ends.
/// Builds its own layout under the HUD canvas when the references are empty, so it needs no prefab wiring.
/// </summary>
public class PatientInspectionPanel : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the PatientRequestTracker found in the scene.")]
    [SerializeField] private PatientRequestTracker tracker;

    [Header("References (built at runtime when empty)")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text symptomText;
    [SerializeField] private TMP_Text severityText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text noticeText;
    [SerializeField] private TMP_Text hintText;

    [Header("Behaviour")]
    [SerializeField] private InputAction closeAction = new InputAction("CloseInspection", InputActionType.Button);
    [Tooltip("Closes when the nurse is farther than this from the patient (metres).")]
    [SerializeField, Min(1f)] private float autoCloseDistance = 4f;
    [SerializeField] private string wrongTreatmentNotice = "That treatment didn't work. Check the medication descriptions and try another one.";

    private static readonly Color PanelBg = new Color(0.07f, 0.07f, 0.07f, 0.92f);
    private static readonly Color Notice = new Color(1.00f, 0.62f, 0.15f, 1f);
    private static readonly Color[] SeverityColors =
    {
        new Color(0.45f, 0.85f, 0.50f, 1f),  // 1 mild
        new Color(1.00f, 0.75f, 0.20f, 1f),  // 2 moderate
        new Color(1.00f, 0.35f, 0.30f, 1f),  // 3 severe
    };

    private Transform nurse;

    public bool IsOpen => panel != null && panel.activeSelf;
    public BasePatient ShownPatient { get; private set; }
    public string ShownSymptom => IsOpen ? symptomText.text : null;
    public string ShownSeverity => IsOpen ? severityText.text : null;
    public string ShownNotice => IsOpen && noticeText.gameObject.activeSelf ? noticeText.text : null;

    private void Awake()
    {
        if (closeAction.bindings.Count == 0)
            closeAction.AddBinding("<Keyboard>/escape");

        if (panel == null)
            BuildLayout();

        panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (tracker == null)
            tracker = FindAnyObjectByType<PatientRequestTracker>();

        if (tracker != null)
        {
            tracker.PatientInspected += OnInspected;
            tracker.WrongTreatmentSurvived += OnWrongTreatmentSurvived;
            tracker.RequestRemoved += OnRequestRemoved;
            tracker.PatientDied += OnPatientDied;
        }

        closeAction.performed += OnClosePerformed;
        closeAction.Enable();
    }

    private void OnDisable()
    {
        if (tracker != null)
        {
            tracker.PatientInspected -= OnInspected;
            tracker.WrongTreatmentSurvived -= OnWrongTreatmentSurvived;
            tracker.RequestRemoved -= OnRequestRemoved;
            tracker.PatientDied -= OnPatientDied;
        }

        closeAction.performed -= OnClosePerformed;
        closeAction.Disable();
        Close();
    }

    private void OnDestroy() => closeAction.Dispose();

    private void Update()
    {
        if (!IsOpen || ShownPatient == null)
            return;

        if (nurse == null)
        {
            NurseItemCarrier carrier = FindAnyObjectByType<NurseItemCarrier>();
            nurse = carrier != null ? carrier.transform : null;
        }

        if (nurse != null && Vector3.Distance(nurse.position, ShownPatient.transform.position) > autoCloseDistance)
            Close();
    }

    private void OnInspected(BasePatient patient)
    {
        // Checking the same patient again closes the panel (E toggles it).
        if (IsOpen && ShownPatient == patient && ShownNotice == null)
            Close();
        else
            Show(patient, null);
    }

    private void OnWrongTreatmentSurvived(BasePatient patient, ItemData _) => Show(patient, wrongTreatmentNotice);

    private void OnRequestRemoved(BasePatient patient, RequestEndReason _)
    {
        if (patient == ShownPatient)
            Close();
    }

    private void OnPatientDied(BasePatient _) => ShowDyingPanel();

    public void ShowDyingPanel()
    {
        // TODO: Insert custom patient death panel implementation.
    }

    /// <summary>Shows the patient's open request. notice: an extra line (e.g. after a wrong treatment).</summary>
    public void Show(BasePatient patient, string notice)
    {
        if (patient == null || !patient.HasActiveRequest)
            return;

        ShownPatient = patient;
        SymptomData symptom = patient.CurrentSymptom;
        int severity = Mathf.Clamp(patient.CurrentSeverity, 1, 3);

        titleText.text = string.IsNullOrEmpty(patient.RoomName)
            ? patient.PatientName
            : $"{patient.PatientName}  ·  {patient.RoomName}";
        symptomText.text = "Symptom: " + symptom.DisplayName;
        severityText.text = MedicalItemText.SeverityLine(severity);
        severityText.color = SeverityColors[severity - 1];

        descriptionText.text = symptom.Description;
        descriptionText.gameObject.SetActive(!string.IsNullOrEmpty(symptom.Description));

        noticeText.text = notice;
        noticeText.gameObject.SetActive(!string.IsNullOrEmpty(notice));

        panel.SetActive(true);
    }

    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);

        ShownPatient = null;
    }

    private void OnClosePerformed(InputAction.CallbackContext _) => Close();

    // ---------------------------------------------------------------- layout

    private void BuildLayout()
    {
        var parent = transform as RectTransform;
        if (parent == null)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            parent = (RectTransform)transform;
        }

        // Top centre, between the HUD's left column (x < 610) and the patient monitor (x > 1316).
        var rt = new GameObject("PatientInspectionPanel", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -40f);
        rt.sizeDelta = new Vector2(620f, 0f);
        panel = rt.gameObject;

        var bg = panel.AddComponent<Image>();
        bg.color = PanelBg;
        bg.raycastTarget = false;

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 20, 20);
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        titleText = Text(rt, "Title", 24, FontStyles.Normal, new Color(1f, 1f, 1f, 0.7f));
        symptomText = Text(rt, "Symptom", 34, FontStyles.Bold, Color.white);
        severityText = Text(rt, "Severity", 28, FontStyles.Bold, Color.white);
        descriptionText = Text(rt, "Description", 22, FontStyles.Italic, new Color(1f, 1f, 1f, 0.85f));
        noticeText = Text(rt, "Notice", 22, FontStyles.Normal, Notice);
        hintText = Text(rt, "Hint", 18, FontStyles.Normal, new Color(1f, 1f, 1f, 0.55f));
        hintText.text = "Esc: close  ·  The medication descriptions in the supply closets list what each one treats";
    }

    private static TMP_Text Text(RectTransform parent, string name, float size, FontStyles style, Color color)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }
}
