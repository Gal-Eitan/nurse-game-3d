using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Every patient room in every level has exactly one sign, bound to its patient, hung over walkable floor.</summary>
public class RoomSignTests
{
    private static readonly string[] Levels =
    {
        TutorialLevelBuilder.ScenePath, EasyLevelBuilder.ScenePath, MediumLevelBuilder.ScenePath, HardLevelBuilder.ScenePath,
    };

    [Test]
    public void RoomNumber_StripsRoomPrefix()
    {
        Assert.AreEqual("201", RoomSign.RoomNumber("Room 201"));
        Assert.AreEqual("ICU", RoomSign.RoomNumber("ICU"));
        Assert.AreEqual("", RoomSign.RoomNumber(null));
    }

    [TestCaseSource(nameof(Levels))]
    public void EveryPatientRoom_HasOneBoundSign(string path)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var patients = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BasePatient>(true)).ToList();
            var signs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RoomSign>(true)).ToList();
            Assert.AreEqual(patients.Count, signs.Count);
            foreach (BasePatient p in patients)
            {
                RoomSign sign = signs.Single(s => s.Patient == p);
                Assert.AreEqual(RoomSign.RoomNumber(p.RoomName), sign.ShownRoom);
                Assert.AreEqual(p.transform.parent, sign.transform.parent, "sign lives under its room");
                Vector3 plate = sign.transform.Find("Plate").position;
                Assert.That(plate.y, Is.InRange(2.0f, 2.4f), "above head height, below the ceiling");
                var texts = sign.GetComponentsInChildren<TMPro.TMP_Text>(true).ToList();
                Assert.IsNotEmpty(texts);
                Assert.IsTrue(texts.All(t => t.text == RoomSign.RoomNumber(p.RoomName)),
                    $"room number only, no patient name: {string.Join(", ", texts.Select(t => t.text))}");
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
