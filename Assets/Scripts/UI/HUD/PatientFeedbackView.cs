using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Short HUD message for treatment outcomes: wrong treatment, expired, died.
/// The treated confirmation is TreatmentConfirmationOnGUI's; empty-handed checks open the
/// PatientInspectionPanel. Wrong-treatment messages never reveal the correct item.
/// </summary>
public class PatientFeedbackView : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the PatientRequestTracker found in the scene.")]
    [SerializeField] private PatientRequestTracker tracker;

    [Header("References (wired by the prefab)")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Image accent;

    [Header("Behaviour")]
    [SerializeField, Min(0.5f)] private float displaySeconds = 2.5f;
    [SerializeField] private Color rejectedColor = new Color(1.00f, 0.55f, 0.12f, 1f);
    [SerializeField] private Color expiredColor = new Color(0.92f, 0.22f, 0.22f, 1f);

    private Coroutine hideRoutine;

    public string ShownMessage => panel != null && panel.activeSelf && messageText != null ? messageText.text : null;

    private void Awake()
    {
        if (panel != null)
            panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (tracker == null)
            tracker = FindAnyObjectByType<PatientRequestTracker>();

        if (tracker == null)
            return;

        tracker.RequestRemoved += OnRequestRemoved;
        tracker.TreatmentRejected += OnTreatmentRejected;
    }

    private void OnDisable()
    {
        if (tracker != null)
        {
            tracker.RequestRemoved -= OnRequestRemoved;
            tracker.TreatmentRejected -= OnTreatmentRejected;
        }

        hideRoutine = null;
    }

    private void OnRequestRemoved(BasePatient patient, RequestEndReason reason)
    {
        if (reason == RequestEndReason.Expired)
            Show($"{patient.PatientName} waited too long  ·  Shift Penalty +{patient.ExpiryPenalty:0.#}%", expiredColor);
        else if (reason == RequestEndReason.Died)
            Show($"{patient.PatientName} died after the wrong treatment  ·  Shift Penalty +{patient.Outcomes.patientDeathPenalty:0.#}%", expiredColor);
        // Treated: shown by TreatmentConfirmationOnGUI. Removed: patient left the level; nothing to tell the player.
    }

    private void OnTreatmentRejected(BasePatient patient, ItemData item)
    {
        if (item == null)
            return;

        string symptom = patient.CurrentSymptom != null ? patient.CurrentSymptom.DisplayName : "this";
        Show($"{item.itemName} doesn't help with {symptom}", rejectedColor);
    }

    public void Show(string message, Color color)
    {
        if (panel == null || messageText == null)
            return;

        messageText.text = message;

        if (accent != null)
            accent.color = color;

        panel.SetActive(true);

        if (hideRoutine != null)
            StopCoroutine(hideRoutine);

        hideRoutine = StartCoroutine(HideAfterDelay());
    }

    private IEnumerator HideAfterDelay()
    {
        yield return new WaitForSeconds(displaySeconds);
        panel.SetActive(false);
        hideRoutine = null;
    }
}
