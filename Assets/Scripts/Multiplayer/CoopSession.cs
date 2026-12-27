using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The two-player co-op session (Photon Fusion, Shared Mode). Lives on the NetworkRunner's object, which
/// survives scene loads: hosting and joining from the menu, the lobby state, starting MediumCoop for both
/// players, leaving, and what happens when the other player disconnects (an on-screen notice with a way back
/// to the menu). The player who creates the session is the Shared Mode master client: Player 1, who runs the
/// patients, the shift timer and the Shift Penalty (see CoopShift, NetworkPatient).
/// </summary>
public class CoopSession : MonoBehaviour, INetworkRunnerCallbacks
{
    public const int MaxPlayers = 2;
    public const string LevelScenePath = "Assets/Scenes/MediumCoop.unity";
    public const string MenuSceneName = "level_load_screen";
    private static readonly Regex ValidName = new("^[A-Za-z0-9_-]{3,20}$");

    /// <summary>The running session, or null.</summary>
    public static CoopSession Current { get; private set; }

    public NetworkRunner Runner { get; private set; }
    public string SessionName { get; private set; }
    public string Status { get; private set; } = "";
    public bool InLevel { get; private set; }
    public bool ShiftEnded { get; private set; }

    /// <summary>Player 1 = the session creator (master client), Player 2 = the one who joined.</summary>
    public int LocalPlayerNumber => Runner != null && Runner.IsSharedModeMasterClient ? 1 : 2;
    public int PlayerCount => Runner != null && Runner.IsRunning ? Runner.ActivePlayers.Count() : 0;
    public bool IsMaster => Runner != null && Runner.IsSharedModeMasterClient;

    /// <summary>Raised when the session state changes (players, status, shutdown); the menu refreshes on it.</summary>
    public event Action Changed;

    private string disconnectNotice;

    public static bool IsValidSessionName(string name) => !string.IsNullOrEmpty(name) && ValidName.IsMatch(name);

    // ================================================================ start / stop

    /// <summary>Creates (host) or joins a session. Returns null on success, otherwise a message for the player.</summary>
    public static async Task<string> Start(string sessionName, bool host)
    {
        sessionName = (sessionName ?? "").Trim();
        if (!IsValidSessionName(sessionName))
            return "Session names are 3-20 letters, digits, - or _.";
        if (Current != null)
            return "Already in a session. Leave it first.";

        var go = new GameObject("CoopRunner");
        DontDestroyOnLoad(go);
        var session = go.AddComponent<CoopSession>();
        session.Runner = go.AddComponent<NetworkRunner>();
        session.SessionName = sessionName;
        session.Status = host ? "Creating session..." : "Joining session...";
        Current = session;
        session.Runner.AddCallbacks(session);

        StartGameResult result = await session.Runner.StartGame(new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = sessionName,
            PlayerCount = MaxPlayers,
            SceneManager = go.AddComponent<NetworkSceneManagerDefault>(),
            EnableClientSessionCreation = host, // joining never creates a session by accident
            IsVisible = true,
            IsOpen = true,
        });

        if (!result.Ok)
        {
            string message = FailureMessage(result.ShutdownReason, host);
            session.Close(false);
            return message;
        }

        // Shared Mode joins an existing session of the same name instead of failing, so check for that.
        if (host && !session.Runner.IsSharedModeMasterClient)
        {
            await session.Leave();
            return $"A session called \"{sessionName}\" already exists. Pick another name or join it.";
        }

        session.Status = host ? "Waiting for Player 2 to join..." : "Joined. Waiting for Player 1 to start the shift...";
        session.Changed?.Invoke();
        return null;
    }

    private static string FailureMessage(ShutdownReason reason, bool host)
    {
        switch (reason)
        {
            case ShutdownReason.GameNotFound: return "No session with that name. Check the name, or host it.";
            case ShutdownReason.GameIsFull: return "That session is full (2 players).";
            case ShutdownReason.GameClosed: return "That shift has already started.";
            case ShutdownReason.GameIdAlreadyExists: return "A session with that name already exists.";
            case ShutdownReason.InvalidAuthentication:
            case ShutdownReason.InvalidRegion: return "Photon rejected the connection. Check the Fusion App ID (Tools > Fusion > Realtime Settings).";
            case ShutdownReason.PhotonCloudTimeout:
            case ShutdownReason.ConnectionTimeout:
            case ShutdownReason.OperationTimeout: return "Could not reach the Photon servers. Check your internet connection.";
            default: return (host ? "Could not create the session: " : "Could not join the session: ") + reason;
        }
    }

    /// <summary>Player 1 starts the shift for both players once Player 2 is in.</summary>
    public bool StartLevel()
    {
        if (!IsMaster || PlayerCount < MaxPlayers || InLevel)
            return false;

        int index = SceneUtility.GetBuildIndexByScenePath(LevelScenePath);
        if (index < 0)
        {
            Status = "MediumCoop is not in Build Settings.";
            Changed?.Invoke();
            return false;
        }

        Runner.SessionInfo.IsOpen = false; // nobody joins a shift in progress
        Runner.LoadScene(SceneRef.FromIndex(index), LoadSceneMode.Single);
        return true;
    }

    /// <summary>Leaves the session (and the runner) from anywhere.</summary>
    public async Task Leave()
    {
        if (Runner != null && Runner.IsRunning)
            await Runner.Shutdown(true, ShutdownReason.Ok);
        else
            Close(true);
    }

    /// <summary>Shuts down and returns to the main menu (used by the in-level notices).</summary>
    public async void LeaveToMenu()
    {
        Time.timeScale = 1f;
        await Leave();
        SceneManager.LoadScene(MenuSceneName);
    }

    /// <summary>Called by CoopShift when the shift ends for everyone (the end screen loads next).</summary>
    public void MarkShiftEnded() => ShiftEnded = true;

    private void Close(bool destroy)
    {
        if (Current == this)
            Current = null;
        Changed?.Invoke();
        if (destroy && this != null)
            Destroy(gameObject);
    }

    // ================================================================ lifetime

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        InLevel = scene.path == LevelScenePath;
        // Back on an end screen or the menu: the co-op session is over.
        if (!InLevel && ShiftEnded)
            _ = Leave();
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    // ================================================================ on-screen notices (level only)

    private void OnGUI()
    {
        if (!InLevel)
            return;

        GUI.depth = -100;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.UpperCenter };
        label.normal.textColor = Color.white;
        string other = LocalPlayerNumber == 1 ? "Player 2" : "Player 1";
        string partner = disconnectNotice == null && PlayerCount >= MaxPlayers ? "connected" : "disconnected";
        GUI.Label(new Rect(Screen.width / 2f - 300, 8, 600, 28),
            $"You are Player {LocalPlayerNumber}   |   {other}: {partner}", label);

        if (disconnectNotice == null || ShiftEnded)
            return;

        float w = 520, h = 170;
        var box = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        GUI.Box(box, "");
        GUI.Box(box, "");
        var big = new GUIStyle(label) { fontSize = 22, wordWrap = true, alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(box.x + 20, box.y + 15, w - 40, 90), disconnectNotice, big);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (GUI.Button(new Rect(box.x + (w - 260) / 2f, box.y + h - 55, 260, 40), "Return to main menu"))
            LeaveToMenu();
    }

    // ================================================================ Fusion callbacks

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (!InLevel)
            Status = IsMaster
                ? (PlayerCount >= MaxPlayers ? "Player 2 joined. Ready to start." : "Waiting for Player 2 to join...")
                : "Joined. Waiting for Player 1 to start the shift...";
        Changed?.Invoke();
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (InLevel && !ShiftEnded)
            disconnectNotice = $"Player {(LocalPlayerNumber == 1 ? 2 : 1)} disconnected. The shift can't continue.";
        else if (!InLevel)
            Status = IsMaster ? "Player 2 left. Waiting for Player 2 to join..." : "Player 1 left the session.";
        Changed?.Invoke();
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
    {
        if (InLevel && !ShiftEnded && disconnectNotice == null && reason != ShutdownReason.Ok)
            disconnectNotice = "Lost the connection to the session (" + reason + ").";
        Status = "Disconnected.";
        Runner = null;
        if (Current == this)
            Current = null;
        Changed?.Invoke();
        // Keep the object while a notice is on screen (its button returns to the menu).
        if (!InLevel || disconnectNotice == null || ShiftEnded)
            Destroy(gameObject);
    }

    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        if (InLevel && !ShiftEnded)
            disconnectNotice = "Lost the connection to the session (" + reason + ").";
        Changed?.Invoke();
    }

    public void OnSceneLoadDone(NetworkRunner runner) => Changed?.Invoke();
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
}
