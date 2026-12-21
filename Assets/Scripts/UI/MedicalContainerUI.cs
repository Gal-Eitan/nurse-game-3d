
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Container menu: lists a MedicalContainer's items with descriptions and "Treats: ..." so the
/// player can work out treatments in-game. Take puts the item in the nurse's hands; Put back
/// empties them into the container (a cabinet's stock is unlimited; a MedicalCart keeps the item,
/// and the list follows its contents). While open the cursor is free (look/move pause) but game time keeps running.
/// 3D port of the 2D MedicalContainerUI, with pooled entries.
/// </summary>
public class MedicalContainerUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private Transform itemListContent;
    [SerializeField] private MedicalItemButton itemButtonPrefab;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text holdingText;
    [SerializeField] private Button putBackButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text messageText;

    [SerializeField] private ScrollRect scrollRect;

    [Header("Input (rebindable)")]
    [SerializeField] private InputAction closeAction = new InputAction("CloseContainer", InputActionType.Button);

    [Tooltip("Scrolls the list wherever the pointer is (the menu is modal).")]
    [SerializeField] private InputAction wheelAction = new InputAction("ScrollContainerWheel", InputActionType.Value);

    [Tooltip("Scrolls one item up; Page Up scrolls a page.")]
    [SerializeField] private InputAction scrollUpAction = new InputAction("ScrollContainerUp", InputActionType.Button);

    [Tooltip("Scrolls one item down; Page Down scrolls a page.")]
    [SerializeField] private InputAction scrollDownAction = new InputAction("ScrollContainerDown", InputActionType.Button);

    [SerializeField, Min(1f)] private float wheelPixelsPerNotch = 90f;

    private readonly List<MedicalItemButton> buttons = new();
    private TMP_Text putBackLabel;
    private MedicalContainer currentContainer;
    private NurseItemCarrier currentNurse;
    private NurseFPSController focusedController;
    private int openedFrame = -1;
    private int closedByKeyFrame = -1;
    private bool cursorWasLocked;

    public bool IsOpen => menuPanel != null && menuPanel.activeSelf;
    public MedicalContainer CurrentContainer => currentContainer;
    public string ShownMessage => messageText != null && messageText.gameObject.activeSelf ? messageText.text : null;

    public IEnumerable<MedicalItemButton> VisibleEntries
    {
        get
        {
            foreach (MedicalItemButton b in buttons)
                if (b.gameObject.activeSelf)
                    yield return b;
        }
    }

    public int PooledEntryCount => buttons.Count;

    private void Awake()
    {
        if (closeAction.bindings.Count == 0)
        {
            closeAction.AddBinding("<Keyboard>/e");
            closeAction.AddBinding("<Keyboard>/escape");
        }

        AddDefaultScrollBindings(wheelAction, scrollUpAction, scrollDownAction);

        if (scrollRect == null && menuPanel != null)
            scrollRect = menuPanel.GetComponentInChildren<ScrollRect>(true);

        // One scroll path only: the wheel is handled here (pointer-independent), so the
        // ScrollRect must not also react to it. Dragging the list still works.
        if (scrollRect != null)
            scrollRect.scrollSensitivity = 0f;

        if (menuPanel != null)
            menuPanel.SetActive(false);

        if (putBackButton != null)
        {
            putBackButton.onClick.AddListener(PutBack);
            putBackLabel = putBackButton.GetComponentInChildren<TMP_Text>(true);
        }

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    /// <summary>Default scroll bindings; also used by the HUD builder so they are serialized and rebindable.</summary>
    public static void AddDefaultScrollBindings(InputAction wheel, InputAction up, InputAction down)
    {
        if (wheel.bindings.Count == 0)
            wheel.AddBinding("<Mouse>/scroll/y");

        if (up.bindings.Count == 0)
        {
            up.AddBinding("<Keyboard>/upArrow");
            up.AddBinding("<Keyboard>/pageUp");
        }

        if (down.bindings.Count == 0)
        {
            down.AddBinding("<Keyboard>/downArrow");
            down.AddBinding("<Keyboard>/pageDown");
        }
    }

    private void OnEnable()
    {
        // Event-driven: fires when the key is processed, independent of frame timing.
        closeAction.performed += OnClosePerformed;
        scrollUpAction.performed += OnScrollUpPerformed;
        scrollDownAction.performed += OnScrollDownPerformed;
        closeAction.Enable();
        wheelAction.Enable();
        scrollUpAction.Enable();
        scrollDownAction.Enable();
    }

    private void OnDisable()
    {
        closeAction.performed -= OnClosePerformed;
        scrollUpAction.performed -= OnScrollUpPerformed;
        scrollDownAction.performed -= OnScrollDownPerformed;
        closeAction.Disable();
        wheelAction.Disable();
        scrollUpAction.Disable();
        scrollDownAction.Disable();

        if (IsOpen)
            Close();
    }

    private void OnDestroy()
    {
        closeAction.Dispose();
        wheelAction.Dispose();
        scrollUpAction.Dispose();
        scrollDownAction.Dispose();
    }

    private void Update()
    {
        // The wheel is a continuous value, read only while the menu is open.
        if (IsOpen)
            ScrollWheel(wheelAction.ReadValue<float>());
    }

    private void OnScrollUpPerformed(InputAction.CallbackContext ctx) => ScrollStep(-1, IsPageKey(ctx));
    private void OnScrollDownPerformed(InputAction.CallbackContext ctx) => ScrollStep(+1, IsPageKey(ctx));

    private static bool IsPageKey(InputAction.CallbackContext ctx) =>
        ctx.control != null && ctx.control.name.StartsWith("page");

    /// <summary>Normalized scroll position: 1 = top of the list, 0 = bottom.</summary>
    public float ScrollPosition => scrollRect != null ? scrollRect.verticalNormalizedPosition : 1f;

    /// <summary>Scrolls by mouse-wheel units (~120 per notch on Windows; negative = down).</summary>
    public void ScrollWheel(float wheel)
    {
        if (Mathf.Approximately(wheel, 0f))
            return;

        float notches = Mathf.Sign(wheel) * Mathf.Max(1f, Mathf.Abs(wheel) / 120f);
        ScrollByPixels(-notches * wheelPixelsPerNotch);
    }

    /// <summary>Scrolls one item (or one page) down for +1, up for -1.</summary>
    public void ScrollStep(int direction, bool page = false)
    {
        if (!IsOpen || scrollRect == null)
            return;

        float step = page ? scrollRect.viewport.rect.height : EntryStride();
        ScrollByPixels(direction * step);
    }

    private float EntryStride()
    {
        float spacing = 0f;
        var layout = itemListContent != null ? itemListContent.GetComponent<VerticalLayoutGroup>() : null;
        if (layout != null)
            spacing = layout.spacing;

        foreach (MedicalItemButton b in buttons)
            if (b.gameObject.activeSelf)
                return ((RectTransform)b.transform).rect.height + spacing;

        return 134f;
    }

    /// <summary>Positive pixels move further down the list.</summary>
    private void ScrollByPixels(float pixels)
    {
        if (!IsOpen || scrollRect == null || scrollRect.content == null || scrollRect.viewport == null)
            return;

        float overflow = scrollRect.content.rect.height - scrollRect.viewport.rect.height;
        if (overflow <= 0f)
            return;

        scrollRect.verticalNormalizedPosition =
            Mathf.Clamp01(scrollRect.verticalNormalizedPosition - pixels / overflow);
    }

    private void OnClosePerformed(InputAction.CallbackContext _)
    {
        // The [E] that opened the menu must not close it in the same frame.
        if (!IsOpen || Time.frameCount == openedFrame)
            return;

        Close();
        // Closing re-locks the cursor; the same [E] press must not reopen the menu via the controller.
        closedByKeyFrame = Time.frameCount;
    }

    /// <summary>The level's PatientRoster: its treatment rules and admitted patients' symptoms build the "Treats:" lines.</summary>
    private PatientRoster Roster
    {
        get
        {
            if (roster == null)
                roster = FindAnyObjectByType<PatientRoster>();
            return roster;
        }
    }

    private PatientRoster roster;

    public void Open(MedicalContainer container, NurseItemCarrier nurse)
    {
        if (container == null || IsOpen || Time.frameCount == closedByKeyFrame)
            return;

        currentContainer = container;
        currentNurse = nurse;
        openedFrame = Time.frameCount;

        if (titleText != null)
            titleText.text = container.ContainerName;

        if (putBackLabel != null)
            putBackLabel.text = container.PutBackLabel;

        BindEntries(container.AvailableItems);
        container.ContentsChanged += OnContentsChanged;

        if (currentNurse != null)
            currentNurse.HeldItemChanged += OnHeldItemChanged;

        RefreshHolding();
        ShowMessage(container.AvailableItems.Count == 0 ? $"The {container.ContainerName} is empty." : null);
        menuPanel.SetActive(true);

        // Always start at the top of the list, and lay it out now so scrolling works immediately.
        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 1f;
        }

        AcquireFocus();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        menuPanel.SetActive(false);

        if (currentContainer != null)
            currentContainer.ContentsChanged -= OnContentsChanged;

        if (currentNurse != null)
            currentNurse.HeldItemChanged -= OnHeldItemChanged;

        currentContainer = null;
        currentNurse = null;
        ReleaseFocus();
    }

    private void BindEntries(IReadOnlyList<MedicalItemData> items)
    {
        int shown = 0;

        foreach (MedicalItemData item in items)
        {
            if (item == null)
                continue;

            if (shown == buttons.Count)
                buttons.Add(Instantiate(itemButtonPrefab, itemListContent));

            MedicalItemData captured = item;
            MedicalItemButton button = buttons[shown];
            button.Setup(captured, MedicalItemText.TreatsLine(captured, Roster != null ? Roster.Registry : null,
                Roster != null ? Roster.AdmittedSymptoms : null), () => Take(captured));
            button.gameObject.SetActive(true);
            button.transform.SetSiblingIndex(shown);
            shown++;
        }

        for (int i = shown; i < buttons.Count; i++)
            buttons[i].gameObject.SetActive(false);
    }

    /// <summary>Puts the item in the nurse's hands and closes the menu.</summary>
    public bool Take(MedicalItemData item)
    {
        if (!IsOpen || item == null)
            return false;

        if (currentNurse == null)
        {
            ShowMessage("No one to carry this.");
            return false;
        }

        if (currentNurse.IsHolding)
        {
            ShowMessage($"Your hands are full. Put back the {currentNurse.HeldItem.itemName} first.");
            return false;
        }

        if (!currentContainer.TryRemove(item))
        {
            ShowMessage($"There's no {item.itemName} here.");
            return false;
        }

        if (!currentNurse.TryHold(item))
        {
            currentContainer.TryStore(item, out _); // couldn't carry it: it stays where it was
            return false;
        }

        Close();
        return true;
    }

    /// <summary>
    /// Puts the held item into the container: a cabinet takes it back into its unlimited stock, a cart
    /// keeps it (if there's room). The item leaves the nurse's hands only if the container accepts it.
    /// </summary>
    public void PutBack()
    {
        if (!IsOpen || currentNurse == null || !currentNurse.IsHolding)
            return;

        ItemData held = currentNurse.HeldItem;
        if (!currentContainer.TryStore(held, out string refusal))
        {
            ShowMessage(refusal ?? $"The {held.itemName} can't go in here.");
            return;
        }

        currentNurse.TakeHeldItem();
        ShowMessage(currentContainer.StoredMessage(held));
    }

    private void OnHeldItemChanged(ItemData _) => RefreshHolding();

    private void OnContentsChanged(MedicalContainer container)
    {
        if (IsOpen && container == currentContainer)
            BindEntries(container.AvailableItems);
    }

    private void RefreshHolding()
    {
        bool holding = currentNurse != null && currentNurse.IsHolding;

        if (holdingText != null)
            holdingText.text = holding ? "Holding: " + currentNurse.HeldItem.itemName : "Hands free";

        if (putBackButton != null)
            putBackButton.gameObject.SetActive(holding);
    }

    private void ShowMessage(string message)
    {
        if (messageText == null)
            return;

        messageText.text = message ?? "";
        messageText.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    private void AcquireFocus()
    {
        focusedController = currentNurse != null ? currentNurse.GetComponentInParent<NurseFPSController>() : null;

        if (focusedController != null)
        {
            focusedController.SetUIFocus(true);
            return;
        }

        // No FPS controller (e.g. test scenes): just free the cursor.
        cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void ReleaseFocus()
    {
        if (focusedController != null)
        {
            focusedController.SetUIFocus(false);
            focusedController = null;
            return;
        }

        if (cursorWasLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
