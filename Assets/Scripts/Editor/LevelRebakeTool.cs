using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: Tools > Last Shift > Re-bake Levels (NavMesh + floor lines)
/// After a level model changes (its walls), re-bakes each existing level's NavMesh into its asset and
/// repaints the floor lines so routes follow the new walls. It also removes a leftover "Seals" object
/// from before the dead-end walls were built into the models. Nothing else in the scenes changes.
/// </summary>
public static class LevelRebakeTool
{
    [MenuItem("Tools/Last Shift/Re-bake Levels (NavMesh + floor lines)")]
    public static void RebakeAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Rebake(TutorialLevelBuilder.ScenePath, TutorialLevelBuilder.NavMeshAssetPath);
        Rebake(EasyLevelBuilder.ScenePath, EasyLevelBuilder.NavMeshAssetPath);
        Rebake(MediumLevelBuilder.ScenePath, MediumLevelBuilder.NavMeshAssetPath);
        Rebake(HardLevelBuilder.ScenePath, HardLevelBuilder.NavMeshAssetPath);
    }

    public static void Rebake(string scenePath, string navMeshAssetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            return;

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Transform level = scene.GetRootGameObjects().Select(g => g.transform).FirstOrDefault(t => t.name.EndsWith("_Level"));
        Transform oldSeals = level != null ? level.Find("Seals") : null;
        if (oldSeals != null)
            Object.DestroyImmediate(oldSeals.gameObject); // superseded: the walls are now part of the model

        LevelBuildKit.RebakeNavMesh(scene, navMeshAssetPath);
        WayfindingPainter.Paint(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{scene.name}: NavMesh re-baked, floor lines repainted.");
    }
}
