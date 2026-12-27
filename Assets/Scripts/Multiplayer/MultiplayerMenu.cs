using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The main menu's Multiplayer panel, built at runtime under the menu Canvas (the menu's Multiplayer button
/// calls Open). Two views: connect (session name, Host Session, Join Session, Back, status) and lobby (session
/// name, players, each player's status, Start Shift for Player 1 once both are in, Leave Session). There is no
/// level choice: co-op is the Medium Co-op level only. Purely local UI; the session lives in CoopSession.
/// </summary>
public class MultiplayerMenu : MonoBehaviour
{
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private Canvas canvas;

    private static readonly Color PanelColor = new(0.07f, 0.12f, 0.14f, 0.94f);
    private static readonly Color ButtonColor = new(0.10f, 0.26f, 0.30f, 1f);
    private static readonly Color AccentText = new(0.80f, 0.93f, 0.95f, 1f);

    private GameObject panel, connectView, lobbyView;
    private TMP_InputField nameField;
    private TextMeshProUGUI statusText, lobbyTitle, playersText, lobbyStatus;
    private Button hostButton, joinButton, startButton;
    private bool busy;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Start()
    {
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        Build();
        panel.SetActive(false);

        // Back from a co-op shift (end screen -> menu): never keep a stale session around.
        if (CoopSession.Current != null)
            _ = CoopSession.Current.Leave();
    }

    public void Open()
    {
        // Hide whichever menu panel is showing (main, login, ...); Back returns to the main panel.
        foreach (Transform sibling in panel.transform.parent)
            if (sibling.gameObject != panel && sibling.name.EndsWith("Panel"))
                sibling.gameObject.SetActive(false);
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        statusText.text = "";
        ShowLobby(CoopSession.Current != null);
    }

    public void Back()
    {
        panel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        CoopSession s = CoopSession.Current;
        bool inSession = s != null && s.Runner != null && s.Runner.IsRunning;
        if (lobbyView.activeSelf != inSession && !busy)
            ShowLobby(inSession);
        if (!inSession)
        {
            hostButton.interactable = joinButton.interactable = !busy;
            return;
        }

        int count = s.PlayerCount;
        bool p1Here = true, p2Here = count >= CoopSession.MaxPlayers;
        lobbyTitle.text = "Session: " + s.SessionName;
        playersText.text =
            $"Players: {count}/{CoopSession.MaxPlayers}\n" +
            $"Player 1: {(s.LocalPlayerNumber == 1 ? "you, " : "")}{(p1Here ? "connected" : "waiting...")}\n" +
            $"Player 2: {(s.LocalPlayerNumber == 2 ? "you, " : "")}{(p2Here ? "connected" : "waiting...")}\n" +
            (p2Here ? "Ready" : "Waiting for players");
        lobbyStatus.text = s.Status;
        startButton.gameObject.SetActive(s.IsMaster);
        startButton.interactable = s.IsMaster && p2Here;
    }

    private void ShowLobby(bool lobby)
    {
        connectView.SetActive(!lobby);
        lobbyView.SetActive(lobby);
    }

    // ---------------------------------------------------------------- actions

    private async void Connect(bool host)
    {
        if (busy) return;
        string name = nameField.text.Trim();
        if (!CoopSession.IsValidSessionName(name))
        {
            statusText.text = "Enter a session name: 3-20 letters, digits, - or _.";
            return;
        }

        busy = true;
        statusText.text = host ? "Creating session..." : "Joining session...";
        string error = await CoopSession.Start(name, host);
        busy = false;
        if (this == null) return;

        if (error != null)
            statusText.text = error;
        else
            ShowLobby(true);
    }

    private void StartShift()
    {
        CoopSession s = CoopSession.Current;
        if (s != null && !s.StartLevel())
            lobbyStatus.text = "Both players must be in the session.";
    }

    private async void Leave()
    {
        if (CoopSession.Current != null)
            await CoopSession.Current.Leave();
        if (this == null) return;
        ShowLobby(false);
        statusText.text = "Left the session.";
    }

    // ---------------------------------------------------------------- layout

    private void Build()
    {
        panel = new GameObject("MultiplayerPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)panel.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(720, 560);
        panel.GetComponent<Image>().color = PanelColor;

        connectView = View("Connect");
        Text(connectView, "Multiplayer", 44, 0, 70, FontStyles.Bold);
        Text(connectView, "Co-op shift for two nurses: Medium Co-op", 22, 0, 125, FontStyles.Italic);
        Text(connectView, "Session name", 24, 0, 185);
        nameField = InputField(connectView, 225);
        hostButton = ButtonAt(connectView, "Host Session", -150, 320, () => Connect(true));
        joinButton = ButtonAt(connectView, "Join Session", 150, 320, () => Connect(false));
        ButtonAt(connectView, "Back", 0, 410, Back);
        statusText = Text(connectView, "", 22, 0, 485);

        lobbyView = View("Lobby");
        lobbyTitle = Text(lobbyView, "Session", 40, 0, 70, FontStyles.Bold);
        playersText = Text(lobbyView, "", 26, 0, 190);
        ((RectTransform)playersText.transform).sizeDelta = new Vector2(640, 170);
        lobbyStatus = Text(lobbyView, "", 22, 0, 320);
        startButton = ButtonAt(lobbyView, "Start Shift", -150, 410, StartShift);
        ButtonAt(lobbyView, "Leave Session", 150, 410, Leave);
    }

    private GameObject View(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(panel.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go;
    }

    private static RectTransform Place(GameObject go, GameObject parent, float x, float top, Vector2 size)
    {
        go.transform.SetParent(parent.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = new Vector2(x, -top);
        return rt;
    }

    private static TextMeshProUGUI Text(GameObject parent, string text, float size, float x, float top, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        Place(go, parent, x, top, new Vector2(660, size * 1.8f));
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.color = AccentText;
        return t;
    }

    private static Button ButtonAt(GameObject parent, string label, float x, float top, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
        go.name = label.Replace(" ", "") + "Button";
        Place(go, parent, x, top, new Vector2(270, 66));
        go.GetComponent<Image>().color = ButtonColor;
        var t = go.GetComponentInChildren<TMP_Text>();
        t.text = label;
        t.fontSize = 26;
        t.color = Color.white;
        var b = go.GetComponent<Button>();
        b.onClick.AddListener(onClick);
        return b;
    }

    private static TMP_InputField InputField(GameObject parent, float top)
    {
        GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        go.name = "SessionNameInput";
        Place(go, parent, 0, top, new Vector2(420, 56));
        var field = go.GetComponent<TMP_InputField>();
        field.characterLimit = 20;
        field.pointSize = 26;
        if (field.placeholder is TMP_Text placeholder)
            placeholder.text = "e.g. nightshift";
        return field;
    }
}
