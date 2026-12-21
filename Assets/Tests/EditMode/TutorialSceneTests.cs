using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Static checks of the generated Tutorial scene (opened additively, never saved).</summary>
public class TutorialSceneTests
{
    private const string ScenePath = "Assets/Scenes/Tutorial.unity";
    private Scene scene;

    [OneTimeSetUp]
    public void Open()
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "Run Tools > Last Shift > Build Tutorial Level");
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
    }

    [OneTimeTearDown]
    public void Close() => EditorSceneManager.CloseScene(scene, true);

    private IEnumerable<T> All<T>() where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    private GameObject Root(string name) => scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);

    [Test]
    public void IsInBuildSettings_AndSampleSceneIsStillThere()
    {
        string[] paths = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
        CollectionAssert.Contains(paths, ScenePath);
        CollectionAssert.Contains(paths, "Assets/Scenes/SampleScene.unity");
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
    public void OldBuildingRemoved_OldKitUiKeptButHidden()
    {
        Assert.IsNull(Root("Hospital_Structure"));
        Assert.IsNotNull(Root("Canvas")); Assert.IsFalse(Root("Canvas").activeSelf);
        Assert.IsNotNull(Root("MedicineCabinetPanel")); Assert.IsFalse(Root("MedicineCabinetPanel").activeSelf);
        Assert.AreEqual(1, All<Transform>().Count(t => t.name == "PlayerSpawn"));
    }

    [Test]
    public void HasSystemsHudAndEventSystem()
    {
        Assert.AreEqual(1, All<PlayerStats>().Count());
        Assert.AreEqual(1, All<ShiftTimer>().Count());
        Assert.AreEqual(1, All<PatientRequestTracker>().Count());
        Assert.AreEqual(1, All<PatientMonitorPanel>().Count());
        Assert.AreEqual(1, All<MedicalContainerUI>().Count());
        Assert.AreEqual(1, All<UnityEngine.EventSystems.EventSystem>().Count(e => e.gameObject.activeInHierarchy));
        Assert.IsNotNull(All<NurseFPSController>().Single().GetComponent<NurseItemCarrier>());

        var timer = new SerializedObject(All<ShiftTimer>().Single());
        Assert.IsFalse(timer.FindProperty("startAutomatically").boolValue, "shift starts when the tutorial ends");
        Assert.IsNotNull(new SerializedObject(All<PlayerStats>().Single()).FindProperty("moveAction").objectReferenceValue);
    }

    [Test]
    public void HasThreeConfiguredPatients()
    {
        List<BasePatient> patients = All<BasePatient>().ToList();
        Assert.AreEqual(3, patients.Count);

        foreach (BasePatient p in patients)
        {
            Assert.IsNotNull(p.GetComponent<PatientTreatmentReceiver>(), p.PatientName);
            Assert.IsNotNull(p.GetComponent<NurseInteractable>(), p.PatientName);
            Assert.IsNotNull(p.GetComponentInChildren<ItemBubble>(true), p.PatientName);
            Assert.IsTrue(new SerializedObject(p.GetComponent<SetPatientScript>()).FindProperty("isOccupied").boolValue);
            Assert.Greater(new SerializedObject(p).FindProperty("possibleSymptoms").arraySize, 0);
            StringAssert.StartsWith("Room ", p.RoomName);
        }

        CollectionAssert.AllItemsAreUnique(patients.Select(p => p.PatientName));
    }

    [Test]
    public void SupplyCloset_StocksEveryCatalogItem()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        MedicalContainer closet = All<MedicalContainer>().Single(c => c is not MedicalCart); // the cart is storage, not supply
        CollectionAssert.AreEquivalent(catalog.Items, closet.AvailableItems);

        using var kit = new PatientDataTestKit();
        CollectionAssert.AreEquivalent(catalog.Items, kit.AssertLevelIsTreatable(scene, "Tutorial")[closet], "still all there at level start");
    }

    [Test]
    public void VendingMachines_UseExistingScript_WiredToPlayerStats()
    {
        PlayerStats stats = All<PlayerStats>().Single();
        var restores = new List<string>();

        foreach (VendingMachine vm in All<VendingMachine>())
        {
            var ev = vm.GetComponent<NurseInteractable>().onInteract;
            Assert.AreEqual(1, ev.GetPersistentEventCount(), vm.name);
            Assert.AreEqual(vm, ev.GetPersistentTarget(0));
            Assert.AreEqual(nameof(VendingMachine.Interact), ev.GetPersistentMethodName(0));

            // The PlayerStats argument is stored in the persistent call.
            var so = new SerializedObject(vm.GetComponent<NurseInteractable>());
            Object arg = so.FindProperty("onInteract.m_PersistentCalls.m_Calls.Array.data[0].m_Arguments.m_ObjectArgument").objectReferenceValue;
            Assert.AreEqual(stats, arg, vm.name);

            restores.Add(new SerializedObject(vm).FindProperty("statToRestore").enumNames[new SerializedObject(vm).FindProperty("statToRestore").enumValueIndex]);
        }

        CollectionAssert.AreEquivalent(new[] { "Energy", "Wakefulness" }, restores);
    }

    [Test]
    public void TutorialManager_IsFullyWired()
    {
        TutorialManager manager = All<TutorialManager>().Single();
        var so = new SerializedObject(manager);
        foreach (string f in new[] { "tutorialUI", "patientArrow", "foodArrow", "drinkArrow", "firstTutorialPatient" })
            Assert.IsNotNull(so.FindProperty(f).objectReferenceValue, f);
        Assert.AreEqual(3, so.FindProperty("allPatients").arraySize);
        Assert.AreEqual(1, so.FindProperty("itemSpawnerArrows").arraySize);

        var first = (BasePatient)so.FindProperty("firstTutorialPatient").objectReferenceValue;
        Assert.IsNotNull(new SerializedObject(first).FindProperty("tutorialSymptom").objectReferenceValue);

        Button cont = All<TutorialUI>().Single().GetComponentInChildren<Button>(true);
        Assert.AreEqual(0, cont.onClick.GetPersistentEventCount(), "no stage is skipped with Continue: each needs its task");

        Assert.AreEqual(nameof(ShiftTimer.StartTimer),
            so.FindProperty("onTutorialCompleted.m_PersistentCalls.m_Calls.Array.data[0].m_MethodName").stringValue);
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
