using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Static checks of the generated Medium level (opened additively, never saved).</summary>
public class MediumSceneTests
{
    private const string ScenePath = MediumLevelBuilder.ScenePath;
    private Scene scene;

    [OneTimeSetUp]
    public void Open()
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "Run Tools > Last Shift > Build Medium Level");
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
    }

    [OneTimeTearDown]
    public void Close() => EditorSceneManager.CloseScene(scene, true);

    private IEnumerable<T> All<T>() where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    [Test]
    public void IsInBuildSettings_AfterEasy()
    {
        List<string> paths = EditorBuildSettings.scenes.Select(s => s.path).ToList();
        Assert.Greater(paths.IndexOf(ScenePath), paths.IndexOf(EasyLevelBuilder.ScenePath));
    }

    [Test]
    public void HasNoMissingScripts()
    {
        foreach (Component c in All<Component>())
            Assert.IsNotNull(c, "missing script");
    }

    [Test]
    public void IsARealShift_SixMinutes_StartsAtOnce()
    {
        Assert.IsEmpty(All<TutorialManager>());
        var timer = new SerializedObject(All<ShiftTimer>().Single());
        Assert.IsTrue(timer.FindProperty("startAutomatically").boolValue);
        Assert.AreEqual(MediumLevelBuilder.ShiftDuration, timer.FindProperty("shiftDuration").stringValue);
    }

    [Test]
    public void FivePatients_WithMediumTuning_AllSymptoms()
    {
        List<BasePatient> patients = All<BasePatient>().ToList();
        Assert.AreEqual(5, patients.Count);
        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        foreach (BasePatient p in patients)
        {
            Assert.AreEqual(MediumLevelBuilder.RequestDuration, p.RequestDuration, p.PatientName);
            Assert.AreEqual(MediumLevelBuilder.ExpiryPenalty, p.ExpiryPenalty, p.PatientName);
            Assert.IsTrue(p.AutomaticRequestsEnabled);
            SerializedProperty pool = new SerializedObject(p).FindProperty("possibleSymptoms");
            Assert.AreEqual(catalog.Symptoms.Count, pool.arraySize, p.PatientName);
        }
        CollectionAssert.AllItemsAreUnique(patients.Select(p => p.PatientName));
        CollectionAssert.AllItemsAreUnique(patients.Select(p => p.RoomName));
    }

    [Test]
    public void SuppliesAreSplit_ButEverySymptomIsTreatable()
    {
        List<MedicalContainer> closets = All<MedicalContainer>().Where(c => c is not MedicalCart).ToList(); // the cart is storage, not supply
        Assert.AreEqual(2, closets.Count);
        Assert.IsEmpty(closets[0].AvailableItems.Intersect(closets[1].AvailableItems), "no item is stocked in both");

        using var kit = new PatientDataTestKit();
        var plan = kit.AssertLevelIsTreatable(scene, "Medium");
        foreach (MedicalContainer closet in closets)
            CollectionAssert.AreEquivalent(closet.AvailableItems, plan[closet], closet.name + " keeps its supplies at level start");
    }

    [Test]
    public void EveryDestination_IsReachableFromSpawn()
    {
        Assert.IsNotNull(All<NavMeshSurface>().Single().navMeshData);
        Vector3 spawn = All<Transform>().Single(t => t.name == "PlayerSpawn").position;
        Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit start, 1f, NavMesh.AllAreas));

        var goals = new Dictionary<string, Vector3>();
        foreach (BasePatient p in All<BasePatient>()) goals[p.PatientName] = p.transform.position + p.transform.right;
        foreach (MedicalContainer c in All<MedicalContainer>()) goals[c.name] = c.transform.position + c.transform.forward * 0.9f;
        foreach (VendingMachine v in All<VendingMachine>()) goals[v.name] = v.transform.position + v.transform.forward * 0.9f;

        foreach (KeyValuePair<string, Vector3> goal in goals)
        {
            Assert.IsTrue(NavMesh.SamplePosition(goal.Value, out NavMeshHit end, 1f, NavMesh.AllAreas), goal.Key);
            var path = new NavMeshPath();
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, goal.Key);
        }
    }
}
