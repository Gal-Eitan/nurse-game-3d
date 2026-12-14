using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Every level has one medical cart at its builder's spot: standing on the floor clear of the walls,
/// usable from the walkway in front of its drawers, and not cutting off any patient, closet or machine.
/// </summary>
public class MedicalCartPlacementTests
{
    private const float FloorTolerance = 0.05f;
    private const float StandOffMetres = 0.75f; // where the nurse stands to use the cart (front of the drawers)
    private const float WallClearance = 0.01f;

    public static IEnumerable<TestCaseData> Levels()
    {
        yield return new TestCaseData(TutorialLevelBuilder.ScenePath, TutorialLevelBuilder.MedicalCartSpot).SetName("Tutorial cart");
        yield return new TestCaseData(EasyLevelBuilder.ScenePath, EasyLevelBuilder.MedicalCartSpot).SetName("Easy cart");
        yield return new TestCaseData(MediumLevelBuilder.ScenePath, MediumLevelBuilder.MedicalCartSpot).SetName("Medium cart");
        yield return new TestCaseData(HardLevelBuilder.ScenePath, HardLevelBuilder.MedicalCartSpot).SetName("Hard cart");
    }

    [TestCaseSource(nameof(Levels))]
    public void CartStandsAtItsSpot_ClearOfWalls_AndReachable(string path, LevelBuildKit.CartSpot spot)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            GameObject[] roots = scene.GetRootGameObjects();
            MedicalCart cart = roots.SelectMany(r => r.GetComponentsInChildren<MedicalCart>(true)).Single();
            Assert.AreEqual(LevelBuildKit.MedicalCartName, cart.name);
            Assert.Less(Vector3.Distance(spot.Position, cart.transform.position), 0.01f, "at the builder's spot");
            Assert.AreEqual(0, new UnityEditor.SerializedObject(cart).FindProperty("availableItems").arraySize, "starts the shift empty");
            Assert.IsNotNull(cart.GetComponent<NurseInteractable>());

            Physics.SyncTransforms();
            var box = cart.GetComponent<BoxCollider>();
            Bounds b = box.bounds;
            Assert.AreEqual(0f, b.min.y, FloorTolerance, "stands on the floor");

            // Nothing but the cart itself (and the floor under it) inside its box: no wall overlap.
            Transform building = roots.Select(r => r.transform).Single(t => t.name.EndsWith("_Level")).Find("Building");
            Vector3 half = Vector3.Scale(box.size, cart.transform.lossyScale) / 2f - Vector3.one * WallClearance;
            Vector3 centre = cart.transform.TransformPoint(box.center) + Vector3.up * 0.1f;
            Collider[] overlaps = Physics.OverlapBox(centre, half, cart.transform.rotation)
                .Where(c => c.transform != cart.transform && !c.transform.IsChildOf(cart.transform)).ToArray();
            Assert.IsEmpty(overlaps.Where(c => c.transform.IsChildOf(building)).Select(c => c.name).ToArray(), "clear of the walls");

            // The nurse can walk to the front of the drawers, and every destination is still reachable.
            Vector3 spawn = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "PlayerSpawn").position;
            Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit start, 1f, NavMesh.AllAreas));
            Vector3 front = cart.transform.position + cart.transform.forward * StandOffMetres;
            AssertReachable(start.position, front, "the front of the cart");

            IEnumerable<Component> destinations = roots.SelectMany(r => r.GetComponentsInChildren<BasePatient>(true)).Cast<Component>()
                .Concat(roots.SelectMany(r => r.GetComponentsInChildren<MedicalContainer>(true)).Where(c => c != cart))
                .Concat(roots.SelectMany(r => r.GetComponentsInChildren<VendingMachine>(true)));
            foreach (Component d in destinations)
                AssertReachable(start.position, d.transform.position, d.name);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void AssertReachable(Vector3 from, Vector3 to, string what)
    {
        Assert.IsTrue(NavMesh.SamplePosition(to, out NavMeshHit end, 1.5f, NavMesh.AllAreas), what + " is near the NavMesh");
        var route = new NavMeshPath();
        NavMesh.CalculatePath(from, end.position, NavMesh.AllAreas, route);
        Assert.AreEqual(NavMeshPathStatus.PathComplete, route.status, what + " is reachable from the spawn");
    }
}
