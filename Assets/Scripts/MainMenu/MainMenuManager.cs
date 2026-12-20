using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System;

public class MainMenuManager : MonoBehaviour
{
    [Header("Panels")]
    // [SerializeField] private GameObject mainPanel;
    // [SerializeField] private GameObject levelSelectionPanel;
    // [SerializeField] private GameObject settingsPanel;
    // [SerializeField] private GameObject loginOrRegisterPanel;

    [SerializeField]
    List<GameObject> panelList = new List<GameObject>();
    Dictionary<string, GameObject> panelsDict = new Dictionary<string, GameObject>();

    [Header("Levels")]
    [Tooltip("When set, replaces the two arrays below (single source shared with LevelManager).")]
    [SerializeField] private GameLevels levels;
    [SerializeField] private string[] levelScenes;

    [Header("Level Information")]
    [SerializeField] private string[] levelDescriptions;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text levelTitleText;

    [Header("Level Buttons (optional, index = level)")]
    [SerializeField] private Button[] levelButtons;
    [SerializeField] private Button startLevelButton;
    [SerializeField] private Color selectedColor = new Color(0.10f, 0.26f, 0.30f, 1f);
    [SerializeField] private Color normalColor = new Color(0.12f, 0.12f, 0.12f, 1f);
    [SerializeField] private string unavailableSuffix = "Coming soon";

    private int selectedLevel = 0;

    public int SelectedLevel => selectedLevel;
    public int LevelCount => levels != null ? levels.Levels.Count : (levelScenes != null ? levelScenes.Length : 0);

    private void Start()
    {
        Time.timeScale = 1f;

        // Coming back from a level: the FPS controller leaves the cursor locked.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetPanelsDict();

        RefreshLevelButtons();
        ShowLoginOrRegister();
    }

    private void SetPanelsDict()
    {
        foreach (var panel in panelList)
        {
            if (panel != null)
            {
                panelsDict[panel.name.Replace("Panel", "")] = panel;
            }
        }
    }

     public void OpenSettings()
    {
        SelectPanel("Settings");
    }

    public void ShowMainMenu()
    {
        Debug.Log("ShowMainMenu called");
        SelectPanel("Main");
    }

    public void ShowLoginOrRegister()
    {
        Debug.Log("ShowLoginOrRegister called");
        SelectPanel("LoginOrRegister");
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void OpenLevelSelection()
    {
        Debug.Log("Start Shift button pressed!");
        SelectPanel("LevelSelection");



        SelectLevel(0);
    }

    public void SelectLevel(int levelIndex)
    {
        if (levelIndex < 0 ||
            levelIndex >= LevelCount)
        {
            return;
        }

        selectedLevel = levelIndex;

        if (levelTitleText != null)
            levelTitleText.text = Title(levelIndex);

        if (descriptionText != null)
        {
            string description = Description(levelIndex);
            descriptionText.text = IsAvailable(levelIndex)
                ? description
                : (string.IsNullOrEmpty(description) ? unavailableSuffix : description + "\n<i>" + unavailableSuffix + "</i>");
        }

        if (startLevelButton != null)
            startLevelButton.interactable = IsAvailable(levelIndex);

        HighlightSelected();
    }

    public void StartSelectedLevel()
    {
        if (selectedLevel < 0 ||
            selectedLevel >= LevelCount ||
            !IsAvailable(selectedLevel))
        {
            return;
        }

        SceneManager.LoadScene(
            SceneName(selectedLevel)
        );
    }

   

    // ---------------------------------------------------------------- level data

    public string SceneName(int i) =>
        levels != null ? levels.Levels[i].sceneName : levelScenes[i];

    public string Title(int i) =>
        levels != null ? levels.Levels[i].title : SceneName(i);

    public string Description(int i) =>
        levels != null ? levels.Levels[i].description
            : (levelDescriptions != null && i < levelDescriptions.Length ? levelDescriptions[i] : "");

    public bool IsAvailable(int i) =>
        i >= 0 && i < LevelCount && Application.CanStreamedLevelBeLoaded(SceneName(i));

    private void RefreshLevelButtons()
    {
        if (levelButtons == null)
            return;

        for (int i = 0; i < levelButtons.Length; i++)
        {
            Button b = levelButtons[i];
            if (b == null)
                continue;

            bool exists = i < LevelCount;
            b.gameObject.SetActive(exists);
            if (!exists)
                continue;

            var label = b.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.text = IsAvailable(i) ? Title(i) : $"{Title(i)}\n<size=70%>{unavailableSuffix}</size>";
        }
    }

    private void HighlightSelected()
    {
        if (levelButtons == null)
            return;

        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] == null || levelButtons[i].targetGraphic == null)
                continue;

            levelButtons[i].targetGraphic.color = i == selectedLevel ? selectedColor : normalColor;
        }
    }

    private void SelectPanel(string panelName)
    {
        foreach (var kvp in panelsDict)
        {
            kvp.Value.SetActive(kvp.Key == panelName);
        }
    }
}
