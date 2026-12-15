#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Level -> end screen -> back, through the real Tutorial and end-screen scenes.</summary>
public class ShiftFlowTests
{
    private const int MaxFrames = 300;

    private static IEnumerator LoadTutorial()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Tutorial.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        // No pause before the end screen in tests.
        var outcome = Object.FindAnyObjectByType<ShiftOutcomeController>();
        typeof(ShiftOutcomeController).GetField("delayBeforeEndScreen",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(outcome, 0f);
    }

    private static IEnumerator WaitForScene(string name)
    {
        for (int i = 0; i < MaxFrames && SceneManager.GetActiveScene().name != name; i++)
            yield return null;
        Assert.AreEqual(name, SceneManager.GetActiveScene().name);
        yield return null; // let Start run
    }

    private static string Text(string path) => GameObject.Find(path).GetComponent<TMP_Text>().text;

    [UnityTest]
    public IEnumerator ShiftTimeUp_ShowsVictoryWithResults_AndPlayAgainReturnsToLevel()
    {
        yield return LoadTutorial();
        Assert.AreEqual("Tutorial", ShiftSession.LastLevelScene);

        // Treat the tutorial patient, then let the shift clock run out. (Playing the tutorial itself is
        // TutorialFlowTests' job; here the patient's request is simply raised.)
        var nurse = Object.FindAnyObjectByType<NurseFPSController>().gameObject;
        var manager = Object.FindAnyObjectByType<TutorialManager>();
        var first = (BasePatient)typeof(TutorialManager).GetField("firstTutorialPatient",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(manager);
        first.GenerateTutorialRequest();
        Assert.IsTrue(first.HasActiveRequest);
        var paracetamol = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Paracetamol.asset");
        nurse.GetComponent<NurseItemCarrier>().TryHold(paracetamol);
        first.GetComponent<NurseInteractable>().Interact(nurse);

        Object.FindAnyObjectByType<ShiftTimer>().onShiftEnd.Invoke();
        yield return WaitForScene("VictoryScreen");

        ShiftResult r = ShiftSession.LastResult;
        Assert.AreEqual(ShiftOutcome.Completed, r.Outcome);
        Assert.AreEqual(1, r.PatientsTreated);
        Assert.AreEqual("Tutorial", r.LevelTitle);
        Assert.AreEqual("1", Text("Canvas/ResultsCard/Stats/Row_Patientstreated/Value"));
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "end screens free the cursor");
        // (Path-based GameObject.Find also returns inactive objects, so check activeInHierarchy.)
        var next = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            b => b.name == "NextLevelButton");
        Assert.IsNotNull(next);
        Assert.IsTrue(next.gameObject.activeInHierarchy, "Easy exists, so the Tutorial's victory offers Next Level");

        Object.FindAnyObjectByType<LevelManager>().RestartLevel();
        yield return WaitForScene("Tutorial");
    }

    [UnityTest]
    public IEnumerator TutorialVictory_NextLevel_LoadsEasy()
    {
        yield return LoadTutorial();
        Object.FindAnyObjectByType<ShiftTimer>().onShiftEnd.Invoke();
        yield return WaitForScene("VictoryScreen");

        Object.FindAnyObjectByType<LevelManager>().NextLevel();
        yield return WaitForScene("Easy");
        Assert.AreEqual("Easy", ShiftSession.LastLevelScene);
    }

    [UnityTest]
    public IEnumerator ShiftPenaltyFull_ShowsGameOver_Dismissed()
    {
        yield return LoadTutorial();
        Object.FindAnyObjectByType<PlayerStats>().ApplyDismissalPenalty(100f);
        yield return WaitForScene("GameOverScreen");

        Assert.AreEqual(ShiftOutcome.Failed, ShiftSession.LastResult.Outcome);
        Assert.AreEqual(ShiftEndReason.Dismissed, ShiftSession.LastResult.Reason);
        StringAssert.Contains("dismissed", Text("Canvas/ResultsCard/ReasonText"));
        Assert.AreEqual("100%", Text("Canvas/ResultsCard/FinalBars/Bar_ShiftPenalty/Value"));
    }

    [UnityTest]
    public IEnumerator HungerEmpty_ShowsGameOver_TooHungry_AndMainMenuWorks()
    {
        yield return LoadTutorial();
        var stats = Object.FindAnyObjectByType<PlayerStats>();
        typeof(PlayerStats).GetMethod("ChangeStat", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(stats, new object[] { PlayerStats.Stat.Energy, -100f });
        stats.SendMessage("Update"); // game-over check runs in Update
        yield return WaitForScene("GameOverScreen");

        Assert.AreEqual(ShiftEndReason.TooHungry, ShiftSession.LastResult.Reason);

        Object.FindAnyObjectByType<LevelManager>().LoadMainMenu();
        yield return WaitForScene("level_load_screen");
        var menu = Object.FindAnyObjectByType<MainMenuManager>();
        Assert.AreEqual(4, menu.LevelCount);
        Assert.IsTrue(menu.IsAvailable(0), "Tutorial is playable");
    }
}
#endif
