
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space bubble above a patient showing their current symptom and urgency.
/// Never shows the treatment. Listens to the patient's events; no per-patient wiring needed.
/// </summary>
public class ItemBubble : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Leave empty to use the BasePatient in a parent object.")]
    [SerializeField] private BasePatient patient;
    [SerializeField] private GameObject visualRoot;
    [SerializeField] private TMP_Text symptomText;
    [SerializeField] private TMP_Text urgencyText;
    [SerializeField] private Image urgencyMarker;
    [SerializeField] private Image symptomIcon;

    [Header("Behaviour")]
    [SerializeField] private bool faceCamera = true;

    [Tooltip("Position the bubble just above the patient's renderers on Start, so no manual placement is needed.")]
    [SerializeField] private bool placeAbovePatient = true;
    [SerializeField, Min(0f)] private float placementMargin = 0.2f;

    private Camera cachedCamera;

    private void Awake()
    {
        if (patient == null)
            patient = GetComponentInParent<BasePatient>();

        HideBubble();
    }

    private void Start()
    {
        if (placeAbovePatient && patient != null)
            PlaceAbovePatient();
    }

    private void PlaceAbovePatient()
    {
        bool found = false;
        var bounds = new Bounds();

        foreach (Renderer r in patient.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.transform.IsChildOf(transform))
                continue;

            if (found) bounds.Encapsulate(r.bounds);
            else { bounds = r.bounds; found = true; }
        }

        if (found)
            transform.position = new Vector3(bounds.center.x, bounds.max.y + placementMargin, bounds.center.z);
    }

    private void OnEnable()
    {
        if (patient == null)
            return;

        patient.RequestCreated += OnPatientRequestCreated;
        patient.UrgencyChanged += OnPatientUrgencyChanged;
        patient.RequestResolved += OnPatientRequestEnded;
        patient.RequestExpired += OnPatientRequestEnded;
        patient.Died += OnPatientRequestEnded;

        if (patient.HasActiveRequest)
            OnRequestCreated();
    }

    private void OnDisable()
    {
        if (patient == null)
            return;

        patient.RequestCreated -= OnPatientRequestCreated;
        patient.UrgencyChanged -= OnPatientUrgencyChanged;
        patient.RequestResolved -= OnPatientRequestEnded;
        patient.RequestExpired -= OnPatientRequestEnded;
        patient.Died -= OnPatientRequestEnded;
    }

    private void LateUpdate()
    {
        if (!faceCamera || visualRoot == null || !visualRoot.activeSelf)
            return;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        if (cachedCamera != null)
            transform.rotation = cachedCamera.transform.rotation;
    }

    public void ShowBubble()
    {
        if (visualRoot != null)
            visualRoot.SetActive(true);
    }

    public void HideBubble()
    {
        if (visualRoot != null)
            visualRoot.SetActive(false);
    }

    public void SetSymptom(SymptomData symptom)
    {
        if (symptomText != null)
            symptomText.text = symptom != null ? symptom.DisplayName : "";

        if (symptomIcon != null)
        {
            Sprite icon = symptom != null ? symptom.Icon : null;
            symptomIcon.sprite = icon;
            symptomIcon.gameObject.SetActive(icon != null);
        }
    }

    public void SetUrgency(UrgencyLevel level)
    {
        UrgencySettings settings = patient != null ? patient.UrgencySettings : null;
        Color color = UrgencySettings.ColorFor(settings, level);

        if (urgencyMarker != null)
            urgencyMarker.color = color;

        if (urgencyText != null)
        {
            urgencyText.text = UrgencySettings.LabelFor(settings, level);
            urgencyText.color = color;
        }
    }

    // Kept public so existing UnityEvent wiring (onRequestCreated / onRequestFulfilled) still works.
    public void OnRequestCreated()
    {
        if (patient == null || !patient.HasActiveRequest)
            return;

        SetSymptom(patient.CurrentSymptom);
        SetUrgency(patient.Urgency);
        ShowBubble();
    }

    public void OnRequestFulfilled()
    {
        HideBubble();
        SetSymptom(null);
    }

    private void OnPatientRequestCreated(BasePatient _) => OnRequestCreated();

    private void OnPatientUrgencyChanged(BasePatient _, UrgencyLevel level) => SetUrgency(level);

    private void OnPatientRequestEnded(BasePatient _) => OnRequestFulfilled();
}
