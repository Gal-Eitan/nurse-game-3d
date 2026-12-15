using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// The level models have the walls that seal their dead-end corridors (added to the .obj files): each is
/// solid and full height at its spot, and the pockets behind them can no longer be walked into.
/// Spots and pockets are in OBJ file space (x, z), like the builders' P().
/// </summary>
public class LevelSealTests
{
    public static IEnumerable<TestCaseData> Levels()
    {
        yield return new TestCaseData(TutorialLevelBuilder.ScenePath,
            new[] { new Vector2(5.4f, 7.1f), new Vector2(15.9f, 7.1f) },
            new[] { new Vector2(2.5f, 7.0f), new Vector2(18.5f, 7.0f) }).SetName("Tutorial");
        yield return new TestCaseData(EasyLevelBuilder.ScenePath,
            new[] { new Vector2(5.0f, 8.9f), new Vector2(18.3f, 8.9f), new Vector2(6.2f, 1.63f), new Vector2(16.8f, 1.68f) },
            new[] { new Vector2(3.3f, 8.9f), new Vector2(20.0f, 8.9f), new Vector2(6.2f, 0.8f), new Vector2(16.8f, 0.8f) }).SetName("Easy");
        yield return new TestCaseData(MediumLevelBuilder.ScenePath,
            new[] { new Vector2(4.65f, 10.57f), new Vector2(19.82f, 9.8f), new Vector2(7.6f, 7.85f), new Vector2(8.2f, 8.1f) },
            new[] { new Vector2(21.5f, 9.8f) }).SetName("Medium"); // incl. the station's squared-off north-west corner
        yield return new TestCaseData(HardLevelBuilder.ScenePath,
            new[] { new Vector2(19.6f, 3.72f) },
            new[] { new Vector2(20.7f, 3.75f) }).SetName("Hard");
    }

    public static IEnumerable<TestCaseData> Entrances()
    {
        yield return new TestCaseData(TutorialLevelBuilder.ScenePath, TutorialLevelBuilder.EntranceOpening).SetName("Tutorial entrance");
        yield return new TestCaseData(EasyLevelBuilder.ScenePath, EasyLevelBuilder.EntranceOpening).SetName("Easy entrance");
        yield return new TestCaseData(MediumLevelBuilder.ScenePath, MediumLevelBuilder.EntranceOpening).SetName("Medium entrance");
        yield return new TestCaseData(HardLevelBuilder.ScenePath, HardLevelBuilder.EntranceOpening).SetName("Hard entrance");
    }

    /// <summary>
    /// The front entrance used to open onto the void. A closed door fills it (from the floor to the lintel
    /// in the model): walking out at any point across the opening hits the door's collider.
    /// </summary>
    [TestCaseSource(nameof(Entrances))]
    public void EntranceIsClosedByADoor(string path, Vector2 opening)
    {
        const float InsideZ = 1f, ProbeSpacing = 0.1f;
        float[] heights = { 0.3f, 1.0f, 1.8f, 2.5f };
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            Transform level = scene.GetRootGameObjects().Select(g => g.transform).Single(t => t.name.EndsWith("_Level"));
            Transform door = level.Find(LevelBuildKit.EntranceDoorName);
            Assert.IsNotNull(door, "entrance door");
            Assert.IsNotNull(door.GetComponent<BoxCollider>(), "the door is solid");

            Physics.SyncTransforms();
            for (float x = opening.x + ProbeSpacing / 2f; x < opening.y; x += ProbeSpacing)
                foreach (float h in heights)
                {
                    Assert.IsTrue(Physics.Raycast(LevelBuildKit.P(x, InsideZ, h), Vector3.back, out RaycastHit hit, InsideZ + 0.5f),
                        $"blocked at file x {x:0.00}, height {h}");
                    Assert.IsTrue(hit.collider.transform.IsChildOf(door) || hit.collider.transform.IsChildOf(level.Find("Building")),
                        $"blocked by the door or the lintel at x {x:0.00}, height {h} (hit {hit.collider.name})");
                }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [TestCaseSource(nameof(Levels))]
    public void ModelWallsSealDeadEnds(string path, Vector2[] walls, Vector2[] pockets)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            Transform level = scene.GetRootGameObjects().Select(g => g.transform).Single(t => t.name.EndsWith("_Level"));
            Assert.IsNull(level.Find("Seals"), "the walls are part of the model now, not separate scene objects");
            Transform building = level.Find("Building");

            Physics.SyncTransforms();
            foreach (Vector2 wall in walls)
            {
                Assert.IsTrue(Physics.Raycast(LevelBuildKit.P(wall.x, wall.y, 4f), Vector3.down, out RaycastHit hit, 5f), $"wall at {wall}");
                Assert.AreEqual(3f, hit.point.y, 0.05f, $"wall at {wall} is full height");
                Assert.IsTrue(hit.collider.transform.IsChildOf(building), $"wall at {wall} is part of the building model");
            }

            Vector3 spawn = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Single(t => t.name == "PlayerSpawn").position;
            Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit start, 1f, NavMesh.AllAreas));
            foreach (Vector2 pocket in pockets)
            {
                if (!NavMesh.SamplePosition(LevelBuildKit.P(pocket.x, pocket.y), out NavMeshHit end, 0.6f, NavMesh.AllAreas))
                    continue; // too small to keep any walkable floor at all: cut off
                var route = new NavMeshPath();
                NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, route);
                Assert.AreNotEqual(NavMeshPathStatus.PathComplete, route.status, $"pocket at {pocket} is sealed off");
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
