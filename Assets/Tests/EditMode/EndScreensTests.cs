using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Wiring of the menu and end-screen scenes (opened additively, never saved).</summary>
public class EndScreensTests
{
    private const string Menu = "Assets/Scenes/EndScreens/level_load_screen.unity";
    private const string Victory = "Assets/Scenes/EndScreens/VictoryScreen.unity";
    private const string GameOver = "Assets/Scenes/EndScreens/GameOverScreen.unity";

    private static T[] InScene<T>(Scene s) where T : Component =>
        s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

    private static void WithScene(string path, System.Action<Scene> check)
    {
        Scene s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try { check(s); }
        finally { EditorSceneManager.CloseScene(s, true); }
    }

    private static void AssertNoMissingScripts(Scene s)
    {
        foreach (Transform t in InScene<Transform>(s))
            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), $"{s.name}/{t.name}");
    }

    private static void AssertClick(Button b, Object target, string method)
    {
        Assert.IsNotNull(b, method + " button");
        Assert.AreEqual(1, b.onClick.GetPersistentEventCount(), b.name);
        Assert.AreEqual(target, b.onClick.GetPersistentTarget(0), b.name + " target");
        Assert.AreEqual(method, b.onClick.GetPersistentMethodName(0), b.name);
    }

    private static Button Button(Scene s, string name) => InScene<Button>(s).FirstOrDefault(b => b.name == name);

    [Test]
    public void BuildSettings_StartAtMenu_ThenLevelsAndEndScreens()
    {
        string[] paths = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
        Assert.AreEqual(Menu, paths[0], "menu is the first scene");
        CollectionAssert.IsSubsetOf(new[] { "Assets/Scenes/Tutorial.unity", Victory, GameOver }, paths);
    }

    [Test]
    public void GameLevels_ListsFourLevels_TutorialFirst()
    {
        var levels = AssetDatabase.LoadAssetAtPath<GameLevels>("Assets/Data/GameLevels.asset");
        CollectionAssert.AreEqual(new[] { "Tutorial", "Easy", "Medium", "Hard" }, levels.Levels.Select(l => l.sceneName).ToArray());
        Assert.IsTrue(levels.Levels.All(l => !string.IsNullOrWhiteSpace(l.title) && !string.IsNullOrWhiteSpace(l.description)));
    }

    [TestCase(Victory, true)]
    [TestCase(GameOver, false)]
    public void EndScreen_IsWired(string path, bool victory)
    {
        WithScene(path, s =>
        {
            AssertNoMissingScripts(s);
            LevelManager lm = InScene<LevelManager>(s).Single();
            Assert.IsNotNull(new SerializedObject(lm).FindProperty("levels").objectReferenceValue, "LevelManager.levels");

            AssertClick(Button(s, "Play Again"), lm, nameof(LevelManager.RestartLevel));
            AssertClick(Button(s, "MainMenuButton"), lm, nameof(LevelManager.LoadMainMenu));
            if (victory) AssertClick(Button(s, "NextLevelButton"), lm, nameof(LevelManager.NextLevel));
            else Assert.IsNull(Button(s, "NextLevelButton"));

            ShiftResultsView view = InScene<ShiftResultsView>(s).Single();
            var so = new SerializedObject(view);
            foreach (string f in new[] { "levelText", "reasonText", "treatedValue", "expiredValue", "wrongValue", "timeValue",
                                         "penaltyFill", "hungerFill", "wakefulnessFill", "penaltyValue", "hungerValue", "wakefulnessValue", "levelManager" })
                Assert.IsNotNull(so.FindProperty(f).objectReferenceValue, f);

            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, InScene<CanvasScaler>(s).First().uiScaleMode);
        });
    }

    [Test]
    public void Menu_IsWired_FourLevels_SettingsHasBack()
    {
        WithScene(Menu, s =>
        {
            AssertNoMissingScripts(s);
            MainMenuManager mm = InScene<MainMenuManager>(s).Single();
            var so = new SerializedObject(mm);
            Assert.IsNotNull(so.FindProperty("levels").objectReferenceValue, "MainMenuManager.levels");
            Assert.IsNotNull(so.FindProperty("startLevelButton").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("levelTitleText").objectReferenceValue);

            SerializedProperty buttons = so.FindProperty("levelButtons");
            Assert.AreEqual(4, buttons.arraySize);
            for (int i = 0; i < 4; i++)
            {
                var b = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                AssertClick(b, mm, nameof(MainMenuManager.SelectLevel));
                var call = new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls.Array.data[0].m_Arguments.m_IntArgument");
                Assert.AreEqual(i, call.intValue, b.name + " selects level " + i);
            }

            AssertClick(Button(s, "SettingsBackButton"), mm, nameof(MainMenuManager.ShowMainMenu));
            AssertClick(Button(s, "StartShiftButton"), mm, nameof(MainMenuManager.OpenLevelSelection));
            AssertClick(Button(s, "StartLevelBUtton"), mm, nameof(MainMenuManager.StartSelectedLevel));
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, InScene<CanvasScaler>(s).First().uiScaleMode);
        });
    }

    [Test]
    public void Tutorial_LevelSystems_EndsShiftsIntoTheEndScreens()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Level/LevelSystems.prefab");
        var outcome = prefab.GetComponent<ShiftOutcomeController>();
        Assert.IsNotNull(outcome);
        var so = new SerializedObject(outcome);
        Assert.AreEqual("VictoryScreen", so.FindProperty("victoryScene").stringValue);
        Assert.AreEqual("GameOverScreen", so.FindProperty("gameOverScene").stringValue);
        Assert.IsNotNull(so.FindProperty("levels").objectReferenceValue);
    }
}
