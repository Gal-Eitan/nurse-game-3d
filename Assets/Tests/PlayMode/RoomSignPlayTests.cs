#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>The sign's accent strip shows the patient's urgency while a request is open and goes idle when it ends.</summary>
public class RoomSignPlayTests
{
    [UnityTest]
    public IEnumerator Accent_FollowsRequest_AndGoesIdleWhenTreated()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Medium.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        BasePatient patient = Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None).First();
        foreach (BasePatient p in Object.FindObjectsByType<BasePatient>(FindObjectsSortMode.None))
            p.DisableAutomaticRequests();
        RoomSign sign = Object.FindObjectsByType<RoomSign>(FindObjectsSortMode.None).Single(s => s.Patient == patient);
        Color idle = sign.CurrentColor;

        var symptom = Resources.FindObjectsOfTypeAll<SymptomData>().First(s => s.Id == "Headache");
        Assert.IsTrue(patient.GenerateSpecificRequest(symptom));
        Assert.AreNotEqual(idle, sign.CurrentColor, "open request shows urgency");
        Assert.AreEqual(UrgencySettings.ColorFor(patient.UrgencySettings, patient.Urgency), sign.CurrentColor);

        MedicalItemData cure = Object.FindObjectsByType<MedicalContainer>(FindObjectsSortMode.None)
            .SelectMany(c => c.AvailableItems).First(i => patient.TreatmentRules.CanTreat(i, symptom));
        Assert.IsTrue(patient.TryTreat(cure));
        Assert.AreEqual(idle, sign.CurrentColor, "treated -> idle");
    }
}
#endif
