using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// First-person controller for the nurse.
/// WASD / arrows = move, mouse = look, Shift = sprint, Ctrl or C = crouch, F = flashlight,
/// E = interact, Space = jump (off by default), Esc = free the mouse.
[RequireComponent(typeof(CharacterController))]
public class NurseFPSController : MonoBehaviour, IMoveCommander
{
    [Header("References (already set in the prefab)")]
    public Transform cameraRoot;
    public Camera playerCamera;
    public Light flashlight;
    public Transform arms;

    [Header("Input Actions")]
    public InputAction moveAction = new InputAction("Move", InputActionType.Value);
    public InputAction lookAction = new InputAction("Look", InputActionType.Value);
    public InputAction pointAction = new InputAction("Point", InputActionType.Value);
    public InputAction sprintAction = new InputAction("Sprint", InputActionType.Button);
    public InputAction crouchAction = new InputAction("Crouch", InputActionType.Button);
    public InputAction jumpAction = new InputAction("Jump", InputActionType.Button);
    public InputAction flashlightAction = new InputAction("Flashlight", InputActionType.Button);
    public InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    public InputAction escapeAction = new InputAction("Escape", InputActionType.Button);
    public InputAction clickAction = new InputAction("Click", InputActionType.Button);

    [Header("Movement")]
    public float walkSpeed = 2.6f;
    public float sprintSpeed = 4.4f;
    public float crouchSpeed = 1.4f;
    public float acceleration = 12f;
    public bool allowJump = false;
    public float jumpHeight = 0.8f;
    public float gravity = -18f;

    [Header("Look")]
    public float lookSensitivity = 1f;
    public float maxPitch = 85f;
    public bool lockCursor = true;

    [Header("Crouch")]
    public float standHeight = 1.7f;
    public float crouchHeight = 1.05f;
    public float standEye = 1.6f;
    public float crouchEye = 0.95f;
    public float crouchLerp = 10f;

    [Header("Head bob")]
    public bool headBob = true;
    public float bobFrequency = 1.6f;
    public float bobAmplitude = 0.03f;

    [Header("Interaction")]
    public float interactDistance = 2.4f;
    public LayerMask interactMask = ~0;
    public bool showCrosshair = true;

    [Header("Start")]
    [Tooltip("If an object named PlayerSpawn exists in the scene, start there")]
    public bool snapToSpawn = true;

    CharacterController cc;
    float pitch;
    Vector3 planar;
    float velocityY;
    float bobTimer;
    float bobOffset;
    float currentHeight;
    float currentEye;
    Vector3 armsStart;
    NurseInteractable target;
    bool cursorLocked;
    int uiFocusCount;

    /// <summary>True while the nurse is sprinting (sprint held while moving forward, not crouching).</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>True while a UI panel (e.g. a medical container) needs the mouse.</summary>
    public bool HasUIFocus => uiFocusCount > 0;

    /// <summary>
    /// Call with true when a panel that needs the mouse opens, false when it closes (calls must pair).
    /// While focused the cursor stays free, so look, movement and interaction pause (time does not),
    /// and clicks go to the UI instead of re-locking the cursor or click-to-move.
    /// </summary>
    public void SetUIFocus(bool focused)
    {
        uiFocusCount = Mathf.Max(0, uiFocusCount + (focused ? 1 : -1));
        SetCursor(uiFocusCount == 0 && lockCursor);
    }

    public UnityEvent<Vector3> onMoveCommand;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (cameraRoot == null && playerCamera != null) cameraRoot = playerCamera.transform.parent;
        currentHeight = standHeight;
        currentEye = standEye;
        if (arms != null) armsStart = arms.localPosition;
        EnsureDefaultActions();
        SetCursor(lockCursor);
    }

    void OnEnable()
    {
        EnsureDefaultActions();
        moveAction.Enable();
        lookAction.Enable();
        pointAction.Enable();
        sprintAction.Enable();
        crouchAction.Enable();
        jumpAction.Enable();
        flashlightAction.Enable();
        interactAction.Enable();
        escapeAction.Enable();
        clickAction.Enable();
    }

    void OnDisable()
    {
        moveAction?.Disable();
        lookAction?.Disable();
        pointAction?.Disable();
        sprintAction?.Disable();
        crouchAction?.Disable();
        jumpAction?.Disable();
        flashlightAction?.Disable();
        interactAction?.Disable();
        escapeAction?.Disable();
        clickAction?.Disable();
    }

    void Start()
    {
        if (!snapToSpawn) return;
        GameObject sp = GameObject.Find("PlayerSpawn");
        if (sp == null) return;
        cc.enabled = false;
        transform.SetPositionAndRotation(sp.transform.position, Quaternion.Euler(0f, sp.transform.eulerAngles.y, 0f));
        cc.enabled = true;
    }

    void Update()
    {
        HandleCursor();

        Vector2 move = Vector2.zero;
        bool sprintHeld = false, crouchHeld = false, jump = false;
        if (cursorLocked)
        {
            DoLook();
            move = moveAction.ReadValue<Vector2>();
            sprintHeld = sprintAction.IsPressed();
            crouchHeld = crouchAction.IsPressed();
            jump = jumpAction.WasPressedThisFrame();
            if (flashlightAction.WasPressedThisFrame() && flashlight != null) flashlight.enabled = !flashlight.enabled;
        }

        // speed
        bool sprinting = sprintHeld && move.y > 0.1f && !crouchHeld;
        IsSprinting = sprinting;
        float speed = crouchHeld ? crouchSpeed : (sprinting ? sprintSpeed : walkSpeed);
        Vector3 wish = transform.right * move.x + transform.forward * move.y;
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        wish *= speed;
        planar = Vector3.Lerp(planar, wish, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

        // gravity / jump
        bool grounded = cc.isGrounded;
        if (grounded && velocityY < 0f) velocityY = -2f;
        if (allowJump && grounded && jump && !crouchHeld) velocityY = Mathf.Sqrt(jumpHeight * -2f * gravity);
        velocityY += gravity * Time.deltaTime;
        cc.Move((planar + Vector3.up * velocityY) * Time.deltaTime);

        // crouch
        float targetH = crouchHeld ? crouchHeight : standHeight;
        float targetEye = crouchHeld ? crouchEye : standEye;
        currentHeight = Mathf.Lerp(currentHeight, targetH, Time.deltaTime * crouchLerp);
        currentEye = Mathf.Lerp(currentEye, targetEye, Time.deltaTime * crouchLerp);
        cc.height = currentHeight;
        cc.center = new Vector3(0f, currentHeight * 0.5f, 0f);

        // head bob
        float speedNow = new Vector3(planar.x, 0f, planar.z).magnitude;
        float bobTarget = 0f;
        if (headBob && grounded && speedNow > 0.2f)
        {
            bobTimer += Time.deltaTime * bobFrequency * speedNow;
            bobTarget = Mathf.Sin(bobTimer * Mathf.PI * 2f) * bobAmplitude;
        }
        bobOffset = Mathf.Lerp(bobOffset, bobTarget, Time.deltaTime * 14f);
        if (cameraRoot != null) cameraRoot.localPosition = new Vector3(0f, currentEye + bobOffset, 0f);
        if (arms != null)
            arms.localPosition = armsStart + new Vector3(Mathf.Cos(bobTimer * Mathf.PI) * bobAmplitude * 0.4f * Mathf.Clamp01(speedNow), bobOffset * 0.6f, 0f);

        // interaction
        FindTarget();
        if (cursorLocked && target != null && interactAction.WasPressedThisFrame()) target.Interact(gameObject);
    }

    public UnityEvent<Vector3> GetOnMoveCommand()
    {
        return this.onMoveCommand;
    }
    void DoLook()
    {
        Vector2 look = lookAction.ReadValue<Vector2>() * 0.1f * lookSensitivity;
        transform.Rotate(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -maxPitch, maxPitch);
        if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void FindTarget()
    {
        target = null;
        if (playerCamera == null) return;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, interactDistance, interactMask, QueryTriggerInteraction.Ignore))
            target = hit.collider.GetComponentInParent<NurseInteractable>();
    }

    void OnGUI()
    {
        if (!showCrosshair || !cursorLocked) return;
        float s = Mathf.Max(4f, Screen.height * 0.006f);
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - s * 0.5f, Screen.height * 0.5f - s * 0.5f, s, s), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (target != null)
        {
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, Screen.height * 0.5f + 28f, Screen.width, 44f), "[E]  " + target.prompt, st);
        }
    }

    // ------------------------------------------------------------- cursor
    void SetCursor(bool locked)
    {
        cursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void HandleCursor()
    {
        cursorLocked = Cursor.lockState == CursorLockMode.Locked;

        if (escapeAction.WasPressedThisFrame())
        {
            SetCursor(false);
        }
        else if (clickAction.WasPressedThisFrame() && !HasUIFocus)
        {
            if (!cursorLocked)
            {
                if (lockCursor) SetCursor(true);
            }
            else if (TryGetClickWorldPoint(out Vector3 point))
            {
                XXX(point);
            }
        }
    }

    bool TryGetClickWorldPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (playerCamera == null) return false;

        Ray ray = cursorLocked
            ? playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
            : playerCamera.ScreenPointToRay(pointAction.ReadValue<Vector2>());
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, ~0, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            return true;
        }

        return false;
    }

    void XXX(Vector3 point)
    {
        Debug.Log("Clicked");
        onMoveCommand.Invoke(point);
    }

    // ------------------------------------------------------------- input defaults
    void EnsureDefaultActions()
    {
        if (moveAction == null) moveAction = new InputAction("Move", InputActionType.Value);
        if (moveAction.bindings.Count == 0)
        {
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
        }

        if (lookAction == null) lookAction = new InputAction("Look", InputActionType.Value);
        if (lookAction.bindings.Count == 0) lookAction.AddBinding("<Mouse>/delta");

        if (pointAction == null) pointAction = new InputAction("Point", InputActionType.Value);
        if (pointAction.bindings.Count == 0) pointAction.AddBinding("<Pointer>/position");

        EnsureButtonAction(ref sprintAction, "Sprint", "<Keyboard>/leftShift");
        EnsureButtonAction(ref crouchAction, "Crouch", "<Keyboard>/leftCtrl", "<Keyboard>/c");
        EnsureButtonAction(ref jumpAction, "Jump", "<Keyboard>/space");
        EnsureButtonAction(ref flashlightAction, "Flashlight", "<Keyboard>/f");
        EnsureButtonAction(ref interactAction, "Interact", "<Keyboard>/e");
        EnsureButtonAction(ref escapeAction, "Escape", "<Keyboard>/escape");
        EnsureButtonAction(ref clickAction, "Click", "<Mouse>/leftButton");
    }

    static void EnsureButtonAction(ref InputAction action, string name, params string[] bindings)
    {
        if (action == null) action = new InputAction(name, InputActionType.Button);
        if (action.bindings.Count == 0)
        {
            foreach (string path in bindings)
                action.AddBinding(path);
        }
    }

    public bool commandWasReset()
    {
        return moveAction.ReadValue<Vector2>().sqrMagnitude > 0.01f;
    }
}