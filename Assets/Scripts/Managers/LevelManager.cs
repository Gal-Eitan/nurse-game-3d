
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene navigation for menus and end screens (buttons call these methods).
/// Ported from the 2D game with fixes: it is no longer a DontDestroyOnLoad singleton (that destroyed
/// each end screen's own instance, leaving its buttons pointing at a dead object), and RestartLevel
/// restarts the level that was just played rather than reloading the end screen itself.
/// </summary>
public class LevelManager : MonoBehaviour
{
    [Header("Level Settings")]
    [Tooltip("Play order used by Next Level. Leave empty to fall back to Build Settings order.")]
    [SerializeField] private GameLevels levels;

    [SerializeField] private string mainMenuScene = "level_load_screen";

    [Tooltip("Menus and end screens need the mouse; levels lock it again themselves.")]
    [SerializeField] private bool freeCursorOnStart = true;

    // Kept from the 2D version (build-index fallback when no GameLevels asset is assigned).
    [SerializeField] private int firstLevelBuildIndex = 1;
    [SerializeField] private bool loopLevels = false;

    public int CurrentLevelIndex =>
        SceneManager.GetActiveScene().buildIndex;

    private void Start()
    {
        Time.timeScale = 1f;

        if (freeCursorOnStart)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    /// <summary>Loads the level after the one just played (victory screen "Next Level").</summary>
    public void NextLevel()
    {
        if (levels != null)
        {
            GameLevels.Level next = levels.NextAvailableAfter(ShiftSession.LastLevelScene);

            if (next != null)
                LoadLevel(next.sceneName);
            else
                LoadMainMenu();

            return;
        }

        int nextLevel = CurrentLevelIndex + 1;

        if (nextLevel >= SceneManager.sceneCountInBuildSettings)
        {
            if (loopLevels)
                LoadLevel(firstLevelBuildIndex);
            else
                Debug.Log("All levels completed!");

            return;
        }

        LoadLevel(nextLevel);
    }

    /// <summary>Plays the last level again (end screens' "Play Again").</summary>
    public void RestartLevel()
    {
        string scene = ShiftSession.LastLevelScene;

        if (!string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene))
            LoadLevel(scene);
        else
            LoadLevel(CurrentLevelIndex);
    }

    public bool HasNextLevel =>
        levels != null && levels.NextAvailableAfter(ShiftSession.LastLevelScene) != null;

    public void LoadLevel(int buildIndex)
    {
        if (buildIndex < 0 ||
            buildIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError(
                $"Invalid level build index: {buildIndex}"
            );
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(buildIndex);
    }

    public void LoadLevel(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' is not in Build Settings.");
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void LoadMainMenu()
    {
        LoadLevel(mainMenuScene);
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }
}
