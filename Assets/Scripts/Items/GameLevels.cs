using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's levels in play order (Tutorial, Easy, Medium, Hard). Single source for the level-select
/// menu and for LevelManager.NextLevel. A level whose scene isn't in Build Settings yet is shown as
/// unavailable instead of failing to load.
/// </summary>
[CreateAssetMenu(fileName = "GameLevels", menuName = "Hospital/Game Levels")]
public class GameLevels : ScriptableObject
{
    [Serializable]
    public class Level
    {
        public string sceneName;
        public string title;
        [TextArea(2, 4)] public string description;
    }

    [SerializeField] private List<Level> levels = new();

    public IReadOnlyList<Level> Levels => levels;

    public int IndexOf(string sceneName) => levels.FindIndex(l => l.sceneName == sceneName);

    public Level Find(string sceneName)
    {
        int i = IndexOf(sceneName);
        return i >= 0 ? levels[i] : null;
    }

    /// <summary>The next level after sceneName that can actually be loaded, or null.</summary>
    public Level NextAvailableAfter(string sceneName)
    {
        for (int i = IndexOf(sceneName) + 1; i < levels.Count && i > 0; i++)
            if (IsAvailable(levels[i]))
                return levels[i];
        return null;
    }

    public static bool IsAvailable(Level level) =>
        level != null && !string.IsNullOrEmpty(level.sceneName) && Application.CanStreamedLevelBeLoaded(level.sceneName);
}
