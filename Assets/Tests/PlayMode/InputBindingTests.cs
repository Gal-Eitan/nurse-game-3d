#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// Real key presses through a virtual keyboard. Two things made earlier versions flaky:
/// (1) by default play-mode keyboard input only reaches the game while the Game view has focus,
/// so these tests route all device input to the game for their duration;
/// (2) the panels now react to InputAction.performed callbacks, and the tests wait for the
/// key to register instead of assuming it lands in a particular frame.
/// </summary>
public class InputBindingTests
{
    private const int MaxFrames = 10;

    private readonly List<Object> created = new();
    private Keyboard keyboard;
    private InputSettings.EditorInputBehaviorInPlayMode savedBehavior;

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static object Get(object target, string field) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    [SetUp]
    public void SetUp()
    {
        savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>("BindingTestKeyboard");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();

        if (keyboard != null)
            InputSystem.RemoveDevice(keyboard);
        keyboard = null;

        InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior;
        Cursor.lockState = CursorLockMode.None;
    }

    private GameObject Hud() =>
        Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/HUD/GameplayHUD.prefab")));

    /// <summary>Presses a key, waits until the press registers and the condition holds, then releases.</summary>
    private IEnumerator Tap(Key key, System.Func<bool> until)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        for (int i = 0; i < MaxFrames && !(keyboard[key].isPressed && until()); i++)
            yield return null;

        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        for (int i = 0; i < MaxFrames && keyboard[key].isPressed; i++)
            yield return null;
    }

    [UnityTest]
    public IEnumerator R_OpensAndClosesPatientMonitor()
    {
        var monitor = Hud().GetComponentInChildren<PatientMonitorPanel>(true);
        yield return null;
        Assert.IsFalse(monitor.IsOpen);

        yield return Tap(Key.R, () => monitor.IsOpen);
        Assert.IsTrue(monitor.IsOpen, "first R opens");

        yield return null;
        Assert.IsTrue(monitor.IsOpen, "releasing R does not toggle");

        yield return Tap(Key.R, () => !monitor.IsOpen);
        Assert.IsFalse(monitor.IsOpen, "second R closes");
    }

    [UnityTest]
    public IEnumerator PatientMonitorKey_IsRebindable_AndHintFollows()
    {
        GameObject hud = Hud();
        var monitor = hud.GetComponentInChildren<PatientMonitorPanel>(true);
        var hint = hud.transform.Find("PatientMonitor/Hint/HintText").GetComponent<TMP_Text>();
        yield return null;

        ((InputAction)Get(monitor, "toggleAction")).ApplyBindingOverride(0, "<Keyboard>/f2");

        yield return Tap(Key.R, () => monitor.IsOpen);
        Assert.IsFalse(monitor.IsOpen, "old key no longer toggles");

        yield return Tap(Key.F2, () => monitor.IsOpen);
        Assert.IsTrue(monitor.IsOpen, "new key toggles");
        StringAssert.Contains("F2", hint.text);
    }

    [UnityTest]
    public IEnumerator Container_ArrowAndPageKeys_ScrollTheList()
    {
        var ui = Hud().GetComponentInChildren<MedicalContainerUI>(true);
        var nurse = Track(new GameObject("Nurse"));
        nurse.AddComponent<NurseItemCarrier>();

        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        var cabinetGo = Track(new GameObject("Cabinet"));
        cabinetGo.SetActive(false);
        cabinetGo.AddComponent<NurseInteractable>();
        var cabinet = cabinetGo.AddComponent<MedicalContainer>();
        typeof(MedicalContainer).GetField("availableItems", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(cabinet, new List<MedicalItemData>(catalog.Items));
        cabinetGo.SetActive(true);
        yield return null;

        cabinet.Interact(nurse);
        yield return null;
        Assert.AreEqual(1f, ui.ScrollPosition, 0.001f, "opens at the top");

        yield return Tap(Key.DownArrow, () => ui.ScrollPosition < 1f);
        float afterOneItem = ui.ScrollPosition;
        Assert.Less(afterOneItem, 1f, "Down scrolls");

        yield return Tap(Key.PageDown, () => ui.ScrollPosition < afterOneItem);
        Assert.Less(ui.ScrollPosition, afterOneItem, "Page Down scrolls further");

        yield return Tap(Key.PageDown, () => ui.ScrollPosition <= 0.001f);
        Assert.AreEqual(0f, ui.ScrollPosition, 0.001f, "clamped at the bottom");

        yield return Tap(Key.UpArrow, () => ui.ScrollPosition > 0f);
        Assert.Greater(ui.ScrollPosition, 0f, "Up scrolls back");
    }

    [UnityTest]
    public IEnumerator Container_ClosesWithEscapeOrE()
    {
        var ui = Hud().GetComponentInChildren<MedicalContainerUI>(true);
        var nurse = Track(new GameObject("Nurse"));
        nurse.AddComponent<NurseItemCarrier>();

        var cabinetGo = Track(new GameObject("Cabinet"));
        cabinetGo.SetActive(false);
        cabinetGo.AddComponent<NurseInteractable>();
        var cabinet = cabinetGo.AddComponent<MedicalContainer>();
        cabinetGo.SetActive(true);
        yield return null;

        cabinet.Interact(nurse);
        yield return null;
        yield return Tap(Key.Escape, () => !ui.IsOpen);
        Assert.IsFalse(ui.IsOpen, "Esc closes");

        yield return null;
        cabinet.Interact(nurse);
        yield return null;
        Assert.IsTrue(ui.IsOpen, "reopens on a later frame");
        yield return Tap(Key.E, () => !ui.IsOpen);
        Assert.IsFalse(ui.IsOpen, "E closes");
    }
}
#endif
