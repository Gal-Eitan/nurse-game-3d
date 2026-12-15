using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: Tools > Last Shift > Place Room Signs (all levels)
/// Adds (or re-mounts) the projecting room signs in levels that already exist, using each level
/// builder's RoomDoors data. Only adds/updates "RoomSign" objects under the patient rooms; nothing else
/// in the scenes is touched. Idempotent.
/// </summary>
public static class RoomSignsTool
{
    [MenuItem("Tools/Last Shift/Place Room Signs (all levels)")]
    public static void PlaceAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Place(TutorialLevelBuilder.ScenePath, TutorialLevelBuilder.RoomDoors);
        Place(EasyLevelBuilder.ScenePath, EasyLevelBuilder.RoomDoors);
        Place(MediumLevelBuilder.ScenePath, MediumLevelBuilder.RoomDoors);
        Place(HardLevelBuilder.ScenePath, HardLevelBuilder.RoomDoors);
    }

    private static void Place(string scenePath, LevelBuildKit.RoomDoor[] doors)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            return;

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int placed = LevelBuildKit.RoomSigns(scene, doors);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{scene.name}: {placed} room sign(s) placed.");
    }
}
