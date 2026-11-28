using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// First-person controller for the nurse.
/// WASD / arrows = move, mouse = look, Shift = sprint, Ctrl or C = crouch, F = flashlight,
/// E = interact, Space = jump (off by default), Esc = free the mouse.
[RequireComponent(typeof(CharacterController))]
public class NurseFPSController : MonoBehaviour
{
    [Header("References (already set in the prefab)")]
    public Transform cameraRoot;
    public Camera playerCamera;
    public Light flashlight;
    public Transform arms;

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

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (cameraRoot == null && playerCamera != null) cameraRoot = playerCamera.transform.parent;
        currentHeight = standHeight;
        currentEye = standEye;
        if (arms != null) armsStart = arms.localPosition;
        SetCursor(lockCursor);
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
            move = ReadMove();
            sprintHeld = SprintHeld();
            crouchHeld = CrouchHeld();
            jump = JumpPressed();
            if (FlashlightPressed() && flashlight != null) flashlight.enabled = !flashlight.enabled;
        }

        // speed
        bool sprinting = sprintHeld && move.y > 0.1f && !crouchHeld;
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
        if (cursorLocked && target != null && InteractPressed()) target.Interact(gameObject);
    }

    void DoLook()
    {
        Vector2 look = ReadLook() * lookSensitivity;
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
        if (EscapePressed()) SetCursor(false);
        else if (!cursorLocked && lockCursor && ClickPressed()) SetCursor(true);
    }

    // ------------------------------------------------------------- input (old + new Input System)
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    Vector2 ReadMove()
    {
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }
    Vector2 ReadLook() { return Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.1f : Vector2.zero; }
    bool SprintHeld() { return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed; }
    bool CrouchHeld() { return Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed); }
    bool JumpPressed() { return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame; }
    bool FlashlightPressed() { return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame; }
    bool InteractPressed() { return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame; }
    bool EscapePressed() { return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame; }
    bool ClickPressed() { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; }
#else
    Vector2 ReadMove() { return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")); }
    Vector2 ReadLook() { return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2f; }
    bool SprintHeld() { return Input.GetKey(KeyCode.LeftShift); }
    bool CrouchHeld() { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C); }
    bool JumpPressed() { return Input.GetKeyDown(KeyCode.Space); }
    bool FlashlightPressed() { return Input.GetKeyDown(KeyCode.F); }
    bool InteractPressed() { return Input.GetKeyDown(KeyCode.E); }
    bool EscapePressed() { return Input.GetKeyDown(KeyCode.Escape); }
    bool ClickPressed() { return Input.GetMouseButtonDown(0); }
#endif
}
