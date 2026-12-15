using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// The bot's hands: a virtual keyboard and mouse. Everything a bot does in the level goes through
/// these devices, exactly like a player's input (WASD/Shift to move, mouse to look, E to interact),
/// so walking speed, collisions, interaction reach and energy drain all apply unchanged.
/// State is queued in LateUpdate and reaches the game at the next frame's input update.
/// </summary>
public class BotInput : MonoBehaviour
{
    // NurseFPSController.DoLook turns by mouse delta * 0.1 * lookSensitivity degrees.
    private const float LookDegreesPerMouseUnit = 0.1f;

    public bool Forward { get; set; }
    public bool Sprint { get; set; }

    private Keyboard keyboard;
    private Mouse mouse;
    private InputSettings.EditorInputBehaviorInPlayMode savedBehavior;
    private InputSettings.BackgroundBehavior savedBackground;
    private float lookSensitivity = 1f;
    private Vector2 pendingLookDegrees;
    private bool interactThisFrame;
    private readonly List<Key> keys = new();

    public void Init(NurseFPSController nurse) => lookSensitivity = Mathf.Max(nurse.lookSensitivity, Mathf.Epsilon);

    /// <summary>Turns the view next frame: x = degrees right, y = degrees up.</summary>
    public void Look(Vector2 degrees) => pendingLookDegrees += degrees;

    /// <summary>Presses E for one frame.</summary>
    public void TapInteract() => interactThisFrame = true;

    public void ReleaseAll()
    {
        Forward = false;
        Sprint = false;
        pendingLookDegrees = Vector2.zero;
        interactThisFrame = false;
    }

    /// <summary>For diagnostics: whether the virtual devices are present and enabled.</summary>
    public string DeviceState => $"keyboard {(keyboard != null && keyboard.enabled ? "on" : "off")}, mouse {(mouse != null && mouse.enabled ? "on" : "off")}";

    private void OnEnable()
    {
        // By default the Input System disables and resets devices when the application loses focus,
        // which would silently freeze the bot whenever the editor window is not in front.
        savedBackground = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        // In the editor, play-mode input only reaches the game while the Game view has focus.
        savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        keyboard = InputSystem.AddDevice<Keyboard>("BotKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("BotMouse");
    }

    private void OnDisable()
    {
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        if (mouse != null) InputSystem.RemoveDevice(mouse);
        keyboard = null;
        mouse = null;
        InputSystem.settings.backgroundBehavior = savedBackground;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior;
#endif
    }

    private void LateUpdate()
    {
        if (keyboard == null || mouse == null)
            return;

        if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
        if (!mouse.enabled) InputSystem.EnableDevice(mouse);

        keys.Clear();
        if (Forward) keys.Add(Key.W);
        if (Sprint) keys.Add(Key.LeftShift);
        if (interactThisFrame) keys.Add(Key.E);
        interactThisFrame = false;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));

        Vector2 delta = pendingLookDegrees / (LookDegreesPerMouseUnit * lookSensitivity);
        pendingLookDegrees = Vector2.zero;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = delta });
    }
}
