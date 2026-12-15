using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Static checks of the generated Easy level (opened additively, never saved).</summary>
public class EasySceneTests
{
    private const string ScenePath = "Assets/Scenes/Easy.unity";
    private Scene scene;

    [OneTimeSetUp]
    public void Open()
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "Run Tools > Last Shift > Build Easy Level");
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
    }

    [OneTimeTearDown]
    public void Close() => EditorSceneManager.CloseScene(scene, true);

    private IEnumerable<T> All<T>() where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    [Test]
    public void IsInBuildSettings_AfterTutorial()
    {
        List<string> paths = EditorBuildSettings.scenes.Select(s => s.path).ToList();
        Assert.Greater(paths.IndexOf(ScenePath), paths.IndexOf("Assets/Scenes/Tutorial.unity"));
        // (Application.CanStreamedLevelBeLoaded only answers in play mode; PlayMode tests cover availability.)
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameLevels>("Assets/Data/GameLevels.asset").Find("Easy"));
    }

    [Test]
    public void HasNoMissingScriptsOrBrokenReferences()
    {
        foreach (Component c in All<Component>())
        {
            Assert.IsNotNull(c, "missing script");
            var so = new SerializedObject(c);
            SerializedProperty p = so.GetIterator();
            while (p.NextVisible(true))
                if (p.propertyType == SerializedPropertyType.ObjectReference)
                    Assert.IsFalse(p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0,
                        $"broken {c.GetType().Name}.{p.propertyPath} on {c.name}");
        }
    }

    [Test]
    public void IsARealShift_NoTutorial_ClockStartsAtOnce()
    {
        Assert.IsEmpty(All<TutorialManager>());
        Assert.IsEmpty(All<TutorialUI>());
        Assert.AreEqual(1, All<ShiftOutcomeController>().Count());
        Assert.AreEqual(1, All<PatientMonitorPanel>().Count());
        Assert.AreEqual(1, All<Transform>().Count(t => t.name == "PlayerSpawn"));

        var timer = new SerializedObject(All<ShiftTimer>().Single());
        Assert.IsTrue(timer.FindProperty("startAutomatically").boolValue);
        Assert.AreEqual("5:00", timer.FindProperty("shiftDuration").stringValue);
    }

    [Test]
    public void ThreePatients_WithEasyTuning()
    {
        List<BasePatient> patients = All<BasePatient>().ToList();
        Assert.AreEqual(3, patients.Count);

        foreach (BasePatient p in patients)
        {
            var so = new SerializedObject(p);
            Assert.AreEqual(EasyLevelBuilder.RequestDuration, p.RequestDuration, p.PatientName);
            Assert.AreEqual(EasyLevelBuilder.ExpiryPenalty, p.ExpiryPenalty, p.PatientName);
            Assert.IsNull(so.FindProperty("tutorialSymptom").objectReferenceValue);
            Assert.IsTrue(p.AutomaticRequestsEnabled);
            Assert.IsNotNull(p.GetComponent<PatientTreatmentReceiver>());
            Assert.IsNotNull(p.GetComponentInChildren<ItemBubble>(true));

            SerializedProperty pool = so.FindProperty("possibleSymptoms");
            var ids = Enumerable.Range(0, pool.arraySize)
                .Select(i => ((SymptomData)pool.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue).Id).ToArray();
            CollectionAssert.AreEquivalent(EasyLevelBuilder.SymptomIds, ids, p.PatientName);
        }

        CollectionAssert.AllItemsAreUnique(patients.Select(p => p.PatientName));
    }

    [Test]
    public void EverySymptomPatientsCanHave_IsTreatableFromTheCloset()
    {
        MedicalContainer closet = All<MedicalContainer>().Single(c => c is not MedicalCart); // the cart is storage, not supply
        foreach (BasePatient p in All<BasePatient>())
        {
            SerializedProperty pool = new SerializedObject(p).FindProperty("possibleSymptoms");
            for (int i = 0; i < pool.arraySize; i++)
            {
                var symptom = (SymptomData)pool.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue;
                Assert.IsTrue(closet.AvailableItems.Any(symptom.IsTreatedBy), symptom.DisplayName + " has a treatment in the closet");
            }
        }
    }

    [Test]
    public void VendingMachines_WiredToThisLevelsPlayerStats()
    {
        PlayerStats stats = All<PlayerStats>().Single();
        var restores = new List<string>();
        foreach (VendingMachine vm in All<VendingMachine>())
        {
            var so = new SerializedObject(vm.GetComponent<NurseInteractable>());
            Assert.AreEqual(nameof(VendingMachine.Interact), vm.GetComponent<NurseInteractable>().onInteract.GetPersistentMethodName(0));
            Assert.AreEqual(stats, so.FindProperty("onInteract.m_PersistentCalls.m_Calls.Array.data[0].m_Arguments.m_ObjectArgument").objectReferenceValue);
            var vso = new SerializedObject(vm);
            restores.Add(vso.FindProperty("statToRestore").enumNames[vso.FindProperty("statToRestore").enumValueIndex]);
        }
        CollectionAssert.AreEquivalent(new[] { "Energy", "Wakefulness" }, restores);
    }

    [Test]
    public void EveryDestination_IsReachableFromSpawn()
    {
        Assert.IsNotNull(All<NavMeshSurface>().Single().navMeshData);
        Vector3 spawn = All<Transform>().Single(t => t.name == "PlayerSpawn").position;
        Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit start, 1f, NavMesh.AllAreas), "spawn on NavMesh");

        var goals = new Dictionary<string, Vector3>();
        foreach (BasePatient p in All<BasePatient>()) goals[p.PatientName] = p.transform.position + p.transform.right;
        foreach (MedicalContainer c in All<MedicalContainer>()) goals[c.name] = c.transform.position + c.transform.forward * 0.9f;
        foreach (VendingMachine v in All<VendingMachine>()) goals[v.name] = v.transform.position + v.transform.forward * 0.9f;

        foreach (KeyValuePair<string, Vector3> goal in goals)
        {
            Assert.IsTrue(NavMesh.SamplePosition(goal.Value, out NavMeshHit end, 1f, NavMesh.AllAreas), goal.Key + " on NavMesh");
            var path = new NavMeshPath();
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, goal.Key);
        }
    }
}
