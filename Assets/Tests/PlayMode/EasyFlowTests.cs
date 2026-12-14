#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Plays the real Easy level: requests arrive on their own, a treatment chosen from the closet works,
/// and finishing the shift reaches the victory screen.</summary>
public class EasyFlowTests
{
    [UnityTest]
    public IEnumerator EasyShift_RequestsArrive_TreatFromCloset_FinishToVictory()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Easy.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        var timer = Object.FindAnyObjectByType<ShiftTimer>();
        Assert.IsTrue(timer.IsRunning, "the shift starts at once on Easy");
        Assert.AreEqual("Easy", ShiftSession.LastLevelScene);

        BasePatient[] patients = Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None);
        foreach (BasePatient p in patients) // fast-forward to the first requests
            typeof(BasePatient).GetField("requestTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(p, 0.01f);
        yield return null;
        yield return null;

        Assert.IsTrue(patients.All(p => p.HasActiveRequest), "every patient presents a symptom on their own");
        Assert.AreEqual(3, Object.FindAnyObjectByType<PatientRequestTracker>().ActiveRequests.Count);

        // Pick the treatment purely from the closet's Treats line, as a player would.
        GameObject nurse = Object.FindAnyObjectByType<NurseFPSController>().gameObject;
        var ui = Object.FindAnyObjectByType<MedicalContainerUI>();
        BasePatient target = patients[0];
        Object.FindObjectsByType<MedicalContainer>(FindObjectsSortMode.None).Single(c => c is not MedicalCart).Interact(nurse); // the supply closet
        ui.VisibleEntries.First(e => e.ShownTreats.Contains(target.CurrentSymptom.DisplayName)).Select();
        target.GetComponent<NurseInteractable>().Interact(nurse);
        Assert.IsFalse(target.HasActiveRequest, "treated");

        var outcome = Object.FindAnyObjectByType<ShiftOutcomeController>();
        typeof(ShiftOutcomeController).GetField("delayBeforeEndScreen",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(outcome, 0f);
        timer.onShiftEnd.Invoke();

        for (int i = 0; i < 300 && SceneManager.GetActiveScene().name != "VictoryScreen"; i++)
            yield return null;
        Assert.AreEqual("VictoryScreen", SceneManager.GetActiveScene().name);
        Assert.AreEqual("Easy", ShiftSession.LastResult.LevelTitle);
        Assert.AreEqual(1, ShiftSession.LastResult.PatientsTreated);

        yield return null;
        // (Not loaded here: later tests build their own closet UI and must not find Medium's.)
        Assert.IsTrue(Object.FindAnyObjectByType<LevelManager>().HasNextLevel, "Medium follows Easy");
    }
}
#endif
