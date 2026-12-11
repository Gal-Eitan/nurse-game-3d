#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Plays the real Tutorial scene from start to finish through the same objects the player uses
/// (TutorialUI Continue, NurseInteractable on the closet / patient / vending machines).
/// </summary>
public class TutorialFlowTests
{
    private TutorialManager manager;
    private TutorialUI ui;
    private GameObject nurse;
    private NurseItemCarrier carrier;
    private MedicalContainerUI containerUI;
    private PlayerStats stats;
    private ShiftTimer timer;
    private BasePatient first;

    [UnitySetUp]
    public IEnumerator LoadTutorial()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Tutorial.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null; // let Start run

        manager = Object.FindAnyObjectByType<TutorialManager>();
        ui = Object.FindAnyObjectByType<TutorialUI>();
        nurse = Object.FindAnyObjectByType<NurseFPSController>().gameObject;
        carrier = nurse.GetComponent<NurseItemCarrier>();
        containerUI = Object.FindAnyObjectByType<MedicalContainerUI>();
        stats = Object.FindAnyObjectByType<PlayerStats>();
        timer = Object.FindAnyObjectByType<ShiftTimer>();
        first = (BasePatient)typeof(TutorialManager)
            .GetField("firstTutorialPatient", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(manager);
    }

    private GameObject Marker(string name) =>
        manager.transform.Find("Markers/" + name).gameObject;

    private void AssertMarkers(bool patient, bool supply, bool food, bool drink)
    {
        Assert.AreEqual(patient, Marker("PatientMarker").activeSelf, $"patient marker at {manager.CurrentStage}");
        Assert.AreEqual(supply, Marker("SupplyMarker").activeSelf, $"supply marker at {manager.CurrentStage}");
        Assert.AreEqual(food, Marker("FoodMarker").activeSelf, $"food marker at {manager.CurrentStage}");
        Assert.AreEqual(drink, Marker("DrinkMarker").activeSelf, $"drink marker at {manager.CurrentStage}");
    }

    private void Use(string objectName) =>
        Object.FindObjectsByType<NurseInteractable>(FindObjectsSortMode.None)
            .Single(i => i.name == objectName).Interact(nurse);

    private void Lower(PlayerStats.Stat stat, float amount) =>
        typeof(PlayerStats).GetMethod("ChangeStat", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(stats, new object[] { stat, -amount });

    [UnityTest]
    public IEnumerator Tutorial_PlaysFromStartToShift()
    {
        Assert.AreEqual(TutorialStage.Introduction, manager.CurrentStage);
        Assert.IsTrue(ui.IsShowingContinue);
        Assert.IsFalse(timer.IsRunning, "shift clock waits for the tutorial");
        Assert.IsTrue(Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None).All(p => !p.AutomaticRequestsEnabled));
        AssertMarkers(false, false, false, false);

        ui.PressContinue();
        Assert.AreEqual(TutorialStage.FirstRequest, manager.CurrentStage);
        Assert.IsTrue(first.HasActiveRequest);
        Assert.IsFalse(first.HasDeadline, "tutorial request never expires");
        StringAssert.Contains(first.CurrentSymptom.DisplayName, ui.transform.Find("Panel/Description").GetComponent<TMP_Text>().text);
        AssertMarkers(true, false, false, false);

        ui.PressContinue();
        Assert.AreEqual(TutorialStage.GrabItem, manager.CurrentStage);
        AssertMarkers(false, true, false, false);

        // Wrong item: tutorial waits.
        Use("SupplyCloset");
        Assert.IsTrue(containerUI.IsOpen);
        containerUI.VisibleEntries.First(e => !e.ShownTreats.Contains(first.CurrentSymptom.DisplayName)).Select();
        Assert.AreEqual(TutorialStage.GrabItem, manager.CurrentStage, "wrong item does not advance");

        // Right item, chosen from the on-screen Treats line.
        Use("SupplyCloset");
        containerUI.PutBack();
        containerUI.VisibleEntries.First(e => e.ShownTreats.Contains(first.CurrentSymptom.DisplayName)).Select();
        Assert.AreEqual(TutorialStage.DeliverItem, manager.CurrentStage);
        AssertMarkers(true, false, false, false);

        first.GetComponent<NurseInteractable>().Interact(nurse);
        Assert.IsFalse(first.HasActiveRequest);
        Assert.IsFalse(carrier.IsHolding);
        Assert.AreEqual(TutorialStage.HungerExplanation, manager.CurrentStage);

        ui.PressContinue();
        Assert.AreEqual(TutorialStage.Hunger, manager.CurrentStage);
        AssertMarkers(false, false, true, false);
        Lower(PlayerStats.Stat.Energy, 50f);
        float hunger = stats.GetValue(PlayerStats.Stat.Energy);
        Use("VendingMachine_Food");
        Assert.Greater(stats.GetValue(PlayerStats.Stat.Energy), hunger, "food restores hunger");
        Assert.AreEqual(TutorialStage.WakefulnessExplanation, manager.CurrentStage);

        ui.PressContinue();
        Assert.AreEqual(TutorialStage.Wakefulness, manager.CurrentStage);
        AssertMarkers(false, false, false, true);
        Lower(PlayerStats.Stat.Wakefulness, 50f);
        float wake = stats.GetValue(PlayerStats.Stat.Wakefulness);
        Use("VendingMachine_Drink");
        Assert.Greater(stats.GetValue(PlayerStats.Stat.Wakefulness), wake, "coffee restores wakefulness");
        Assert.AreEqual(TutorialStage.FinalExplanation, manager.CurrentStage);

        ui.PressContinue();
        Assert.AreEqual(TutorialStage.Completed, manager.CurrentStage);
        AssertMarkers(false, false, false, false);
        Assert.IsFalse(ui.transform.Find("Panel").gameObject.activeSelf);
        Assert.IsTrue(timer.IsRunning, "shift clock starts after the tutorial");
        Assert.IsTrue(Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None).All(p => p.AutomaticRequestsEnabled));
        yield return null;
    }

    [UnityTest]
    public IEnumerator Hud_ShowsPhysicalKeyName_RegardlessOfKeyboardLayout()
    {
        yield return null;
        var hint = Object.FindAnyObjectByType<PatientMonitorPanel>().transform.Find("Hint/HintText").GetComponent<TMP_Text>();
        StringAssert.StartsWith("[R]", hint.text);
    }
}
#endif
