using TMPro;
using UnityEngine;

/// <summary>
/// Hospital-style projecting sign beside a patient's door: room number + patient name on both faces,
/// and an accent strip that shows the patient's urgency colour while they need treatment (idle colour
/// otherwise), so rooms can be found and prioritised from the corridor. Event-driven.
/// </summary>
public class RoomSign : MonoBehaviour
{
    [SerializeField] private BasePatient patient;

    [Header("References (wired by the prefab)")]
    [SerializeField] private TMP_Text[] roomTexts;
    [SerializeField] private TMP_Text[] nameTexts;
    [SerializeField] private Renderer accent;

    [SerializeField] private Color idleColor = new Color(0.36f, 0.80f, 0.85f, 1f);

    private MaterialPropertyBlock block;

    public BasePatient Patient => patient;
    public Color CurrentColor { get; private set; }
    public string ShownRoom => roomTexts != null && roomTexts.Length > 0 && roomTexts[0] != null ? roomTexts[0].text : null;

    /// <summary>"Room 201" -> "201"; anything else is shown as-is.</summary>
    public static string RoomNumber(string roomName) =>
        string.IsNullOrEmpty(roomName) ? "" :
        roomName.StartsWith("Room ") ? roomName.Substring(5) : roomName;

    /// <summary>Links the sign to a patient and fills its text (also used by level builders in the editor).</summary>
    public void Bind(BasePatient target)
    {
        patient = target;
        RefreshText();
    }

    private void OnEnable()
    {
        if (patient == null)
            return;

        patient.RequestCreated += OnRequestCreated;
        patient.UrgencyChanged += OnUrgencyChanged;
        patient.RequestResolved += OnRequestEnded;
        patient.RequestExpired += OnRequestEnded;
    }

    private void OnDisable()
    {
        if (patient == null)
            return;

        patient.RequestCreated -= OnRequestCreated;
        patient.UrgencyChanged -= OnUrgencyChanged;
        patient.RequestResolved -= OnRequestEnded;
        patient.RequestExpired -= OnRequestEnded;
    }

    private void Start()
    {
        RefreshText();
        if (patient != null && patient.HasActiveRequest)
            SetUrgency(patient.Urgency);
        else
            SetColor(idleColor);
    }

    private void RefreshText()
    {
        if (patient == null)
            return;

        string number = RoomNumber(patient.RoomName);
        if (roomTexts != null)
            foreach (TMP_Text t in roomTexts)
                if (t != null) t.text = number;

        if (nameTexts != null)
            foreach (TMP_Text t in nameTexts)
                if (t != null) t.text = patient.PatientName;
    }

    private void OnRequestCreated(BasePatient p) => SetUrgency(p.Urgency);
    private void OnUrgencyChanged(BasePatient _, UrgencyLevel level) => SetUrgency(level);
    private void OnRequestEnded(BasePatient _) => SetColor(idleColor);

    private void SetUrgency(UrgencyLevel level) =>
        SetColor(UrgencySettings.ColorFor(patient != null ? patient.UrgencySettings : null, level));

    private void SetColor(Color color)
    {
        CurrentColor = color;
        if (accent == null)
            return;

        block ??= new MaterialPropertyBlock();
        accent.GetPropertyBlock(block);
        block.SetColor("_BaseColor", color); // URP Lit
        block.SetColor("_Color", color);     // built-in fallback
        accent.SetPropertyBlock(block);
    }
}
