using UnityEngine;

/// <summary>
/// A short on-screen confirmation (Unity OnGUI) when a patient gets the right medication.
/// Shows for displaySeconds of real time, then hides.
/// </summary>
public class TreatmentConfirmationOnGUI : MonoBehaviour
{
    [Tooltip("Leave empty to use the PatientRequestTracker found in the scene.")]
    [SerializeField] private PatientRequestTracker tracker;

    [SerializeField, Min(0.5f)] private float displaySeconds = 2.5f;
    [SerializeField] private Color textColor = new Color(0.27f, 0.85f, 0.42f, 1f);

    private string message;
    private float hideAt;
    private GUIStyle style;
    private Texture2D background;

    /// <summary>The message on screen right now, or null.</summary>
    public string ShownMessage => message != null && Time.unscaledTime < hideAt ? message : null;

    private void OnEnable()
    {
        if (tracker == null)
            tracker = FindAnyObjectByType<PatientRequestTracker>();

        if (tracker != null)
            tracker.RequestRemoved += OnRequestRemoved;
    }

    private void OnDisable()
    {
        if (tracker != null)
            tracker.RequestRemoved -= OnRequestRemoved;
    }

    private void OnDestroy()
    {
        if (background != null)
            Destroy(background);
    }

    private void OnRequestRemoved(BasePatient patient, RequestEndReason reason)
    {
        if (reason == RequestEndReason.Treated)
            Show($"{patient.PatientName} was treated successfully");
    }

    public void Show(string text)
    {
        message = text;
        hideAt = Time.unscaledTime + displaySeconds;
    }

    private void OnGUI()
    {
        if (ShownMessage == null)
            return;

        if (style == null)
        {
            background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.05f, 0.85f));
            background.Apply();

            style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
            };
            style.normal.background = background;
            style.normal.textColor = textColor;
        }

        // Sized to the screen so it reads the same at any resolution (1080p reference).
        float scale = Screen.height / 1080f;
        style.fontSize = Mathf.RoundToInt(30 * scale);
        float width = 720f * scale, height = 70f * scale;
        var rect = new Rect((Screen.width - width) / 2f, Screen.height * 0.24f, width, height);
        GUI.Box(rect, message, style);
    }
}
