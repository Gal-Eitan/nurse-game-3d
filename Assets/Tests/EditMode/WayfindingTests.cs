using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Every level has painted floor lines to each supply closet and the break room, lying on walkable floor.</summary>
public class WayfindingTests
{
    private static readonly string[] Levels = WayfindingPainter.LevelScenes;

    [TestCaseSource(nameof(Levels))]
    public void EveryDestination_HasALine_FromTheEntrance(string path)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            GameObject[] roots = scene.GetRootGameObjects();
            var closets = roots.SelectMany(r => r.GetComponentsInChildren<MedicalContainer>(true)).Where(c => c is not MedicalCart).ToList();
            var lines = roots.SelectMany(r => r.GetComponentsInChildren<WayfindingLine>(true)).ToList();
            Assert.AreEqual(closets.Count + 1, lines.Count, "one line per closet plus the break room");
            CollectionAssert.IsSubsetOf(closets.Select(c => c.ContainerName), lines.Select(l => l.Destination));
            Assert.IsTrue(lines.Any(l => l.Destination == "Break Room" && l.Target.GetComponent<VendingMachine>() != null));

            Transform paint = roots.Single(r => r.name == WayfindingPainter.RootName).transform.Find("Paint");
            Mesh mesh = paint.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(AssetDatabase.Contains(mesh), "the mesh is an asset, not scene-only data");
            Assert.AreEqual(lines.Count, mesh.subMeshCount);
            Assert.AreEqual(lines.Count, paint.GetComponent<MeshRenderer>().sharedMaterials.Length);

            Vector3 spawn = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "PlayerSpawn").position;
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < lines.Count; i++)
            {
                Vector3[] own = mesh.GetIndices(i).Select(v => vertices[v]).ToArray();
                Assert.IsNotEmpty(own, lines[i].Destination);
                Assert.Less(own.Min(v => Flat(v - spawn)), 1.5f, lines[i].Destination + " line starts at the entrance");
                Assert.Less(own.Min(v => Flat(v - lines[i].Target.position)), 1.6f, lines[i].Destination + " line reaches it");
                Assert.IsTrue(lines[i].GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text == lines[i].Destination.ToUpperInvariant()),
                    lines[i].Destination + " is named on the floor");

                // Lines are paint on walkable floor: never through walls or furniture.
                foreach (Vector3 v in own.Where((_, k) => k % 8 == 0))
                {
                    Assert.IsTrue(NavMesh.SamplePosition(v, out NavMeshHit hit, 0.75f, NavMesh.AllAreas), $"{lines[i].Destination} at {v}");
                    Assert.Less(Flat(hit.position - v), 0.6f, $"{lines[i].Destination} at {v} is off the walkable floor");
                }
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
}
