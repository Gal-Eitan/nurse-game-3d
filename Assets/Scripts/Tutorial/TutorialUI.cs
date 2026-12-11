using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class TutorialUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private GameObject continueButton;

    [Header("Input (rebindable)")]
    [Tooltip("Presses Continue without the mouse (the FPS controller keeps the cursor locked).")]
    [SerializeField] private InputAction continueAction = new InputAction("TutorialContinue", InputActionType.Button);

    public bool IsShowingContinue => panel != null && panel.activeSelf && continueButton != null && continueButton.activeSelf;
    public string ShownTitle => titleText != null ? titleText.text : null;

    private void Awake()
    {
        if (continueAction.bindings.Count == 0)
        {
            continueAction.AddBinding("<Keyboard>/enter");
            continueAction.AddBinding("<Keyboard>/numpadEnter");
        }
    }

    private void OnEnable()
    {
        continueAction.performed += OnContinuePerformed;
        continueAction.Enable();
    }

    private void OnDisable()
    {
        continueAction.performed -= OnContinuePerformed;
        continueAction.Disable();
    }

    private void OnDestroy() => continueAction.Dispose();

    private void OnContinuePerformed(InputAction.CallbackContext _) => PressContinue();

    /// <summary>Same as clicking the Continue button (only while it is shown).</summary>
    public void PressContinue()
    {
        if (!IsShowingContinue)
            return;

        Button button = continueButton.GetComponent<Button>();
        if (button != null)
            button.onClick.Invoke();
    }

    public void ShowMessage(
        string title,
        string description,
        bool showButton = false)
    {
        panel.SetActive(true);

        titleText.text = title;
        descriptionText.text = description;

        continueButton.SetActive(showButton);
    }

    public void Hide()
    {
        panel.SetActive(false);
    }
}
