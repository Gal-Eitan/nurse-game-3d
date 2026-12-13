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
/// Plays the real Tutorial scene from start to finish through the same objects the player uses: a
/// virtual keyboard and mouse (BotInput) for walking, looking and sprinting, and NurseInteractable on the
/// closet / patient / vending machines. Every stage needs its task; Enter (Continue) never skips one.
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
    private BotInput input;

    private const float WalkNorthMetres = 3.3f; // more than the 3 m walk goal, still inside the hall
    private const float MoveTimeoutSeconds = 8f;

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

        input = new GameObject("TestInput").AddComponent<BotInput>();
        input.Init(nurse.GetComponent<NurseFPSController>());
        BotShiftRunner.FocusGameView(); // the nurse only moves and looks with the cursor locked in the Game view
        Cursor.lockState = CursorLockMode.Locked;
    }

    [UnityTearDown]
    public IEnumerator ReleaseInput()
    {
        if (input != null)
            Object.Destroy(input.gameObject); // removes the virtual devices, restores input settings
        Cursor.lockState = CursorLockMode.None;
        yield return null;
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

    // ------------------------------------------------------------- real input (as the player)

    private IEnumerator Frames(float seconds, System.Func<bool> until = null)
    {
        float end = Time.time + seconds;
        while (Time.time < end && (until == null || !until()))
        {
            if (Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked; // the editor frees it when another window has focus
            yield return null;
        }
    }

    /// <summary>Holds W (and Shift if sprinting) until the stage changes; turns around at walls.</summary>
    private IEnumerator WalkUntilStageChanges(bool sprint, float timeoutSeconds)
    {
        TutorialStage stage = manager.CurrentStage;
        input.Forward = true;
        input.Sprint = sprint;
        Vector3 last = nurse.transform.position;
        float blockedFor = 0f, end = Time.time + timeoutSeconds;
        while (manager.CurrentStage == stage && Time.time < end)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;
            yield return null;
            Vector3 now = nurse.transform.position;
            blockedFor = Vector3.Distance(now, last) < 0.01f ? blockedFor + Time.deltaTime : 0f;
            last = now;
            if (blockedFor > 0.2f)
            {
                input.Look(new Vector2(180f, 0f)); // reached a wall: turn around
                blockedFor = 0f;
            }
        }
        input.ReleaseAll();
    }

    [UnityTest]
    public IEnumerator Tutorial_EveryStageNeedsItsTask_EnterNeverSkips()
    {
        // 1. Movement: walking alone isn't enough, the mouse must turn the view too.
        Assert.AreEqual(TutorialStage.Movement, manager.CurrentStage);
        Assert.IsFalse(timer.IsRunning, "shift clock waits for the tutorial");
        Assert.IsTrue(Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None).All(p => !p.AutomaticRequestsEnabled));
        Assert.IsFalse(first.HasActiveRequest, "no request before the patient stage");
        Assert.IsFalse(stats.WakefulnessDraining, "no tiredness while learning to move");
        AssertMarkers(false, false, false, false);
        AssertEnterDoesNothing();

        float startZ = nurse.transform.position.z;
        input.Forward = true;
        yield return Frames(MoveTimeoutSeconds, () => nurse.transform.position.z > startZ + WalkNorthMetres);
        input.ReleaseAll();
        yield return Frames(0.2f);
        Assert.AreEqual(TutorialStage.Movement, manager.CurrentStage, "walked, but hasn't looked around yet");

        input.Look(new Vector2(180f, 0f));
        yield return Frames(1f, () => manager.CurrentStage != TutorialStage.Movement);
        Assert.AreEqual(TutorialStage.Sprint, manager.CurrentStage);
        AssertEnterDoesNothing();

        // 2. Sprint: walking doesn't count, only distance covered while sprinting.
        input.Forward = true;
        yield return Frames(0.6f);
        input.ReleaseAll();
        Assert.AreEqual(TutorialStage.Sprint, manager.CurrentStage, "walking isn't sprinting");
        yield return WalkUntilStageChanges(sprint: true, MoveTimeoutSeconds);
        Assert.AreEqual(TutorialStage.CheckPatient, manager.CurrentStage);

        // 3. Check on the patient (E, empty-handed).
        Assert.IsTrue(first.HasActiveRequest);
        Assert.IsFalse(first.HasDeadline, "tutorial request never expires");
        AssertMarkers(true, false, false, false);
        AssertEnterDoesNothing();
        first.GetComponent<NurseInteractable>().Interact(nurse);
        Assert.AreEqual(TutorialStage.GrabItem, manager.CurrentStage);
        StringAssert.Contains(first.CurrentSymptom.DisplayName, ui.transform.Find("Panel/Description").GetComponent<TMP_Text>().text);
        AssertMarkers(false, true, false, false);
        AssertEnterDoesNothing();

        // 4. Wrong item: the tutorial waits. Right item, chosen from the on-screen Treats line.
        Use("SupplyCloset");
        Assert.IsTrue(containerUI.IsOpen);
        containerUI.VisibleEntries.First(e => !e.ShownTreats.Contains(first.CurrentSymptom.DisplayName)).Select();
        Assert.AreEqual(TutorialStage.GrabItem, manager.CurrentStage, "wrong item does not advance");
        Use("SupplyCloset");
        containerUI.PutBack();
        containerUI.VisibleEntries.First(e => e.ShownTreats.Contains(first.CurrentSymptom.DisplayName)).Select();
        Assert.AreEqual(TutorialStage.DeliverItem, manager.CurrentStage);
        AssertMarkers(true, false, false, false);
        AssertEnterDoesNothing();

        // 5. Deliver it.
        first.GetComponent<NurseInteractable>().Interact(nurse);
        Assert.IsFalse(first.HasActiveRequest);
        Assert.IsFalse(carrier.IsHolding);
        Assert.AreEqual(TutorialStage.Hunger, manager.CurrentStage);
        AssertMarkers(false, false, true, false);
        Assert.IsFalse(timer.IsRunning, "the shift clock still waits");
        Assert.IsTrue(stats.WakefulnessDraining, "tiredness starts when sent to the food machine");
        float awake = stats.GetValue(PlayerStats.Stat.Wakefulness);
        yield return Frames(0.5f);
        Assert.Less(stats.GetValue(PlayerStats.Stat.Wakefulness), awake, "wakefulness drains before the shift starts");
        AssertEnterDoesNothing();

        // 6. Eat.
        Lower(PlayerStats.Stat.Energy, 50f);
        float hunger = stats.GetValue(PlayerStats.Stat.Energy);
        Use("VendingMachine_Food");
        Assert.Greater(stats.GetValue(PlayerStats.Stat.Energy), hunger, "food restores hunger");
        Assert.AreEqual(TutorialStage.Wakefulness, manager.CurrentStage);
        AssertMarkers(false, false, false, true);
        AssertEnterDoesNothing();

        // 7. Drink.
        Lower(PlayerStats.Stat.Wakefulness, 50f);
        float wake = stats.GetValue(PlayerStats.Stat.Wakefulness);
        Use("VendingMachine_Drink");
        Assert.Greater(stats.GetValue(PlayerStats.Stat.Wakefulness), wake, "coffee restores wakefulness");

        // 8. The shift starts at once; its message goes away by itself.
        Assert.AreEqual(TutorialStage.Completed, manager.CurrentStage);
        AssertMarkers(false, false, false, false);
        Assert.IsTrue(timer.IsRunning, "shift clock starts after the tutorial");
        Assert.IsTrue(Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None).All(p => p.AutomaticRequestsEnabled));
        Assert.IsTrue(ui.transform.Find("Panel").gameObject.activeSelf, "'shift begins' message");
        Assert.IsFalse(ui.IsShowingContinue);

        float messageSeconds = (float)typeof(TutorialManager)
            .GetField("shiftStartMessageSeconds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(manager);
        yield return new WaitForSeconds(messageSeconds + 0.5f);
        Assert.IsFalse(ui.transform.Find("Panel").gameObject.activeSelf, "the message hides itself");
    }

    /// <summary>No stage shows Continue, and pressing it (Enter) never moves the tutorial on.</summary>
    private void AssertEnterDoesNothing()
    {
        TutorialStage stage = manager.CurrentStage;
        Assert.IsFalse(ui.IsShowingContinue, $"no Continue at {stage}");
        ui.PressContinue();
        Assert.AreEqual(stage, manager.CurrentStage, $"Enter doesn't skip {stage}");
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
