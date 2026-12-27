using System.Collections.Generic;
using System.Linq;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > Last Shift > Multiplayer > Set Up Co-op
/// Wires the Photon Fusion co-op mode into the project, idempotently (safe to re-run):
///   1. Assets/Prefabs/Multiplayer/CoopNurseAvatar.prefab: NetworkObject, NetworkTransform, CoopAvatar, the
///      Nurse_Player model, a name tag, a collider and a NurseInteractable for item handoffs.
///   2. MediumCoop.unity (build it first with Tools > Last Shift > Build Medium Co-op Level): a NetworkObject
///      and NetworkPatient on every bed, and a "CoopNetwork" root with NetworkObject + CoopShift.
///   3. MediumCoopGameConfig: patients are not shuffled, so both players' copies admit the same patient per bed.
///   4. The main menu: "Start Shift" reads "Single Player", a "Multiplayer" button below it opens the
///      MultiplayerMenu panel (built at runtime).
///   5. Build Settings: MediumCoop is listed; Fusion's demo scene is not.
/// </summary>
public static class CoopSetupTool
{
    public const string AvatarPrefabPath = "Assets/Prefabs/Multiplayer/CoopNurseAvatar.prefab";
    public const string MenuScenePath = "Assets/Scenes/EndScreens/level_load_screen.unity";
    private const string NurseModelPath = "Assets/Hospital3D/Models/Nurse_Player.obj";
    private const string FusionDemoScene = "Assets/Photon/FusionDemos/Fusion-Intro-Shared/Scenes/FusionIntroShared.unity";

    [MenuItem("Tools/Last Shift/Multiplayer/Set Up Co-op")]
    public static void SetUp()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MediumCoopLevelBuilder.ScenePath) == null)
        {
            Debug.LogError("Build the level first: Tools > Last Shift > Build Medium Co-op Level.");
            return;
        }

        GameObject avatar = BuildAvatarPrefab();
        ConfigureGameConfig();
        SetUpLevel(avatar);
        SetUpMenu();
        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Co-op set up: avatar prefab, MediumCoop networking, menu and Build Settings.");
    }

    // ---------------------------------------------------------------- avatar

    public static GameObject BuildAvatarPrefab()
    {
        string folder = System.IO.Path.GetDirectoryName(AvatarPrefabPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "Multiplayer");

        var root = new GameObject("CoopNurseAvatar");
        try
        {
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NurseModelPath), root.transform);
            model.name = "Model";
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.localPosition = Vector3.zero;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.92f, 0f);
            capsule.height = 1.84f;
            capsule.radius = 0.3f;

            var interactable = root.AddComponent<NurseInteractable>();
            interactable.prompt = "Player";

            var tagGo = new GameObject("NameTag", typeof(RectTransform));
            tagGo.transform.SetParent(root.transform, false);
            tagGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            var tag = tagGo.AddComponent<TextMeshPro>();
            tag.text = "Player";
            tag.fontSize = 3f;
            tag.alignment = TextAlignmentOptions.Center;
            tag.enableWordWrapping = false;
            ((RectTransform)tagGo.transform).sizeDelta = new Vector2(3f, 1f);

            var coop = root.AddComponent<CoopAvatar>();
            var so = new SerializedObject(coop);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            SerializedProperty tinted = so.FindProperty("tintedRenderers");
            tinted.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
                tinted.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.FindProperty("nameTag").objectReferenceValue = tag;
            so.FindProperty("interactable").objectReferenceValue = interactable;
            so.FindProperty("bodyCollider").objectReferenceValue = capsule;
            so.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, AvatarPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ---------------------------------------------------------------- data

    private static void ConfigureGameConfig()
    {
        GameConfigSO config = MediumCoopLevelBuilder.EnsureGameConfig();
        if (config == null)
            return;
        var so = new SerializedObject(config);
        so.FindProperty("randomizePatientAssignment").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
    }

    // ---------------------------------------------------------------- level

    private static void SetUpLevel(GameObject avatarPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(MediumCoopLevelBuilder.ScenePath, OpenSceneMode.Single);

        foreach (BasePatient patient in Object.FindObjectsByType<BasePatient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (patient.GetComponent<NetworkObject>() == null) patient.gameObject.AddComponent<NetworkObject>();
            if (patient.GetComponent<NetworkPatient>() == null) patient.gameObject.AddComponent<NetworkPatient>();
        }

        GameObject network = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "CoopNetwork")
            ?? new GameObject("CoopNetwork");
        if (network.GetComponent<NetworkObject>() == null) network.AddComponent<NetworkObject>();
        CoopShift shift = network.GetComponent<CoopShift>();
        if (shift == null) shift = network.AddComponent<CoopShift>();
        var so = new SerializedObject(shift);
        so.FindProperty("avatarPrefab").objectReferenceValue = avatarPrefab.GetComponent<NetworkObject>();
        so.FindProperty("secondSpawnName").stringValue = MediumCoopLevelBuilder.SecondSpawnName;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene); // Fusion bakes the scene's NetworkObjects on save
    }

    // ---------------------------------------------------------------- menu

    private static void SetUpMenu()
    {
        Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        GameObject canvas = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Canvas");
        Transform mainPanel = canvas != null ? canvas.transform.Find("MainPanel") : null;
        Transform startButton = mainPanel != null ? mainPanel.Find("StartShiftButton") : null;
        if (startButton == null)
        {
            Debug.LogError("Menu: Canvas/MainPanel/StartShiftButton not found; menu not changed.");
            return;
        }

        SetLabel(startButton.gameObject, "Single Player");

        GameObject manager = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainMenuManager")
            ?? new GameObject("MainMenuManager");
        MultiplayerMenu menu = manager.GetComponent<MultiplayerMenu>();
        if (menu == null) menu = manager.AddComponent<MultiplayerMenu>();
        var so = new SerializedObject(menu);
        so.FindProperty("mainPanel").objectReferenceValue = mainPanel.gameObject;
        so.FindProperty("canvas").objectReferenceValue = canvas.GetComponent<Canvas>();
        so.ApplyModifiedPropertiesWithoutUndo();

        Transform multiplayer = mainPanel.Find("MultiplayerButton");
        if (multiplayer == null)
        {
            multiplayer = Object.Instantiate(startButton.gameObject, mainPanel).transform;
            multiplayer.name = "MultiplayerButton";
            multiplayer.SetSiblingIndex(startButton.GetSiblingIndex() + 1);
            InsertBelow(mainPanel, (RectTransform)startButton, (RectTransform)multiplayer);
        }
        SetLabel(multiplayer.gameObject, "Multiplayer");

        Button button = multiplayer.GetComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, menu.Open);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>
    /// Makes room for one more button row: a vertical layout group places it but squeezes every row to the
    /// panel's height, so the panel grows by a row; without one, the rows below move down too.
    /// </summary>
    private static void InsertBelow(Transform panel, RectTransform above, RectTransform inserted)
    {
        if (panel.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup layout)
        {
            ((RectTransform)panel).sizeDelta += new Vector2(0f, above.rect.height + layout.spacing);
            return;
        }
        if (panel.GetComponent<LayoutGroup>() != null)
            return;

        var rows = new List<RectTransform>();
        foreach (Transform child in panel)
            if (child != inserted && child.GetComponent<Button>() != null)
                rows.Add((RectTransform)child);
        rows.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
        float step = rows.Count > 1 ? Mathf.Abs(rows[0].anchoredPosition.y - rows[1].anchoredPosition.y) : above.sizeDelta.y + 20f;

        inserted.anchoredPosition = above.anchoredPosition - new Vector2(0f, step);
        foreach (RectTransform row in rows)
            if (row.anchoredPosition.y < above.anchoredPosition.y)
                row.anchoredPosition -= new Vector2(0f, step);

        var panelRect = (RectTransform)panel;
        panelRect.sizeDelta += new Vector2(0f, step);
    }

    private static void SetLabel(GameObject button, string text)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null)
            return;
        var so = new SerializedObject(label);
        so.FindProperty("m_text").stringValue = text;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- build settings

    private static void ConfigureBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != FusionDemoScene).ToList();
        if (!scenes.Any(s => s.path == MediumCoopLevelBuilder.ScenePath))
            scenes.Add(new EditorBuildSettingsScene(MediumCoopLevelBuilder.ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
