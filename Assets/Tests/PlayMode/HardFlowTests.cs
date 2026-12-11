#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Plays the real Hard level: six patients request on their own, the right treatment has to be
/// found in one of three closets (by reading them, as a player would), and the shift ends in victory
/// with no level after Hard.</summary>
public class HardFlowTests
{
    [UnityTest]
    public IEnumerator HardShift_FindTreatmentAcrossClosets_FinishToVictory()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hard.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        var timer = Object.FindAnyObjectByType<ShiftTimer>();
        Assert.IsTrue(timer.IsRunning, "the shift starts at once on Hard");
        Assert.AreEqual("Hard", ShiftSession.LastLevelScene);

        BasePatient[] patients = Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None);
        Assert.AreEqual(6, patients.Length);
        foreach (BasePatient p in patients) // fast-forward to the first requests
            typeof(BasePatient).GetField("requestTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(p, 0.01f);
        yield return null;
        yield return null;
        Assert.IsTrue(patients.All(p => p.HasActiveRequest), "every patient presents a symptom on their own");

        // Treat two patients, each by checking the closets' Treats lines until one stocks a cure.
        GameObject nurse = Object.FindAnyObjectByType<NurseFPSController>().gameObject;
        var ui = Object.FindAnyObjectByType<MedicalContainerUI>();
        MedicalContainer[] closets = Object.FindObjectsByType<MedicalContainer>(FindObjectsSortMode.None);
        foreach (BasePatient target in patients.Take(2))
        {
            MedicalItemButton cure = null;
            foreach (MedicalContainer closet in closets)
            {
                closet.Interact(nurse);
                cure = ui.VisibleEntries.FirstOrDefault(e => e.ShownTreats.Contains(target.CurrentSymptom.DisplayName));
                if (cure != null) break;
                ui.Close();
                yield return null;
            }
            Assert.IsNotNull(cure, target.CurrentSymptom.DisplayName + " is treatable from some closet");
            cure.Select();
            target.GetComponent<NurseInteractable>().Interact(nurse);
            Assert.IsFalse(target.HasActiveRequest, target.PatientName + " treated");
            yield return null;
        }

        var outcome = Object.FindAnyObjectByType<ShiftOutcomeController>();
        typeof(ShiftOutcomeController).GetField("delayBeforeEndScreen",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(outcome, 0f);
        timer.onShiftEnd.Invoke();

        for (int i = 0; i < 300 && SceneManager.GetActiveScene().name != "VictoryScreen"; i++)
            yield return null;
        Assert.AreEqual("VictoryScreen", SceneManager.GetActiveScene().name);
        Assert.AreEqual("Hard", ShiftSession.LastResult.LevelTitle);
        Assert.AreEqual(2, ShiftSession.LastResult.PatientsTreated);

        yield return null;
        Assert.IsFalse(Object.FindAnyObjectByType<LevelManager>().HasNextLevel, "Hard is the last level");
    }
}
#endif
