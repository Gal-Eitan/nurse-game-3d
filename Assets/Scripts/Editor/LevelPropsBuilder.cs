using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menu: Tools > Last Shift > Build Level Props
/// Builds reusable level prefabs into Assets/Prefabs/Level:
///  - LevelSystems: PlayerStats (+ Move action), ShiftTimer, PatientRequestTracker, ShiftOutcomeController
///    (loads the victory / game over screen). Drop into any level.
///  - VendingMachine_Food / VendingMachine_Drink: low-poly machines from primitives and the existing
///    Hospital3D materials, using the existing VendingMachine script (wire NurseInteractable.onInteract
///    -> VendingMachine.Interact(PlayerStats) in the scene, where PlayerStats lives).
///  - TutorialMarker: camera-facing arrow (2D game's arrow sprite) for TutorialManager.
///  - MedicalCart: the generated cart model (MedicalCartModelBuilder) with a MedicalCart container that
///    starts empty: the nurse can put items in and take them out again through the container menu.
/// </summary>
public static class LevelPropsBuilder
{
    public const string Folder = "Assets/Prefabs/Level";
    private const string MaterialFolder = "Assets/Hospital3D/Materials/";
    private const string ArrowSpritePath = "Assets/Art/Icons/Tutorial/TutorialArrow.png";

    [MenuItem("Tools/Last Shift/Build Level Props")]
    public static void Build()
    {
        EnsureFolder();
        ConfigureArrowSprite();

        // Levels hold overrides/wiring on instances of these prefabs (e.g. the Tutorial's shift length
        // and vending-machine -> PlayerStats wiring). Recreating a prefab drops those, so existing
        // prefabs are only updated in place (missing components added), never rebuilt.
        BuildOrUpdate("LevelSystems", BuildLevelSystems, EnsureLevelSystems);
        BuildOrUpdate("VendingMachine_Food", () => BuildVendingMachine("VendingMachine_Food", VendingMachine.StatType.Energy, "SNACKS", "M_Red", "Buy a snack  (+Hunger)"), null);
        BuildOrUpdate("VendingMachine_Drink", () => BuildVendingMachine("VendingMachine_Drink", VendingMachine.StatType.Wakefulness, "COFFEE", "M_Cap_Blue", "Buy a coffee  (+Wakefulness)"), null);
        BuildOrUpdate("TutorialMarker", BuildTutorialMarker, null);
        BuildOrUpdate("RoomSign", BuildRoomSign, NumberOnlyRoomSign);
        BuildOrUpdate("MedicalCart", BuildMedicalCart, FitCartCollider);

        AssetDatabase.SaveAssets();
        Debug.Log("Level props created/updated in " + Folder);
    }

    private static void BuildOrUpdate(string name, System.Func<GameObject> build, System.Action<GameObject> update)
    {
        string path = Folder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Save(build(), name);
            return;
        }

        if (update == null)
            return;

        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            update(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path); // same asset: object IDs and overrides survive
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>Adds anything newer versions of LevelSystems need, without touching what's there.</summary>
    private static void EnsureLevelSystems(GameObject root)
    {
        var outcome = root.GetComponent<ShiftOutcomeController>();
        if (outcome == null)
            outcome = root.AddComponent<ShiftOutcomeController>();

        var so = new SerializedObject(outcome);
        if (so.FindProperty("levels").objectReferenceValue == null)
        {
            so.FindProperty("levels").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameLevels>(GameLevelsPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public const string GameLevelsPath = "Assets/Data/GameLevels.asset";

    // ---------------------------------------------------------------- systems

    private static GameObject BuildLevelSystems()
    {
        var root = new GameObject("LevelSystems");
        var stats = root.AddComponent<PlayerStats>();
        root.AddComponent<ShiftTimer>();
        root.AddComponent<PatientRequestTracker>();

        // Hunger and wakefulness drain while the project's Move action has input.
        InputActionReference move = AssetDatabase
            .LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions")
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == "Move" && r.action.actionMap?.name == "Player");

        if (move == null)
            Debug.LogError("LevelPropsBuilder: Player/Move action not found; hunger/wakefulness won't drain.");

        var so = new SerializedObject(stats);
        so.FindProperty("moveAction").objectReferenceValue = move;
        so.ApplyModifiedPropertiesWithoutUndo();

        EnsureLevelSystems(root); // end-of-shift flow
        return root;
    }

    // ---------------------------------------------------------------- vending machine

    private static GameObject BuildVendingMachine(string name, VendingMachine.StatType stat, string label, string bodyMaterial, string prompt)
    {
        var root = new GameObject(name);

        // Front faces +Z (same convention as the medical closets).
        Box(root, "Body", new Vector3(0, 0.95f, 0), new Vector3(0.9f, 1.9f, 0.75f), bodyMaterial);
        Box(root, "Window", new Vector3(-0.08f, 1.12f, 0.38f), new Vector3(0.6f, 1.0f, 0.02f), "M_F_Dark");
        for (int row = 0; row < 3; row++)
        {
            float y = 0.8f + row * 0.3f;
            Box(root, "Shelf" + row, new Vector3(-0.08f, y - 0.07f, 0.36f), new Vector3(0.56f, 0.02f, 0.06f), "M_Metal");
            for (int i = 0; i < 4; i++)
                Box(root, $"Product{row}_{i}", new Vector3(-0.29f + i * 0.14f, y, 0.36f), new Vector3(0.09f, 0.12f, 0.05f),
                    (row + i) % 2 == 0 ? "M_F_Yellow" : "M_F_White");
        }
        Box(root, "Keypad", new Vector3(0.32f, 1.15f, 0.38f), new Vector3(0.16f, 0.5f, 0.02f), "M_F_Metal");
        Box(root, "Slot", new Vector3(-0.08f, 0.35f, 0.38f), new Vector3(0.6f, 0.16f, 0.02f), "M_F_Dark");
        Box(root, "Sign", new Vector3(0, 1.78f, 0.38f), new Vector3(0.86f, 0.2f, 0.02f), "M_F_White");

        var text = new GameObject("Label", typeof(RectTransform));
        text.transform.SetParent(root.transform, false);
        text.transform.localPosition = new Vector3(0, 1.78f, 0.395f);
        text.transform.localRotation = Quaternion.Euler(0, 180, 0); // TMP faces -Z by default
        var tmp = text.AddComponent<TextMeshPro>();
        tmp.text = label;
        tmp.fontSize = 1.6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.1f, 0.1f, 0.1f);
        ((RectTransform)text.transform).sizeDelta = new Vector2(0.8f, 0.2f);

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.95f, 0);
        col.size = new Vector3(0.9f, 1.9f, 0.75f);

        var interactable = root.AddComponent<NurseInteractable>();
        interactable.prompt = prompt;

        var machine = root.AddComponent<VendingMachine>();
        var so = new SerializedObject(machine);
        so.FindProperty("statToRestore").enumValueIndex = (int)stat;
        so.ApplyModifiedPropertiesWithoutUndo();

        return root;
    }

    private static void Box(GameObject parent, string name, Vector3 center, Vector3 size, string material)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        Object.DestroyImmediate(cube.GetComponent<Collider>()); // one collider on the root
        cube.transform.SetParent(parent.transform, false);
        cube.transform.localPosition = center;
        cube.transform.localScale = size;

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + material + ".mat");
        if (mat == null)
            Debug.LogWarning("LevelPropsBuilder: missing material " + material);
        else
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ---------------------------------------------------------------- room sign

    /// <summary>
    /// Projecting (blade) sign: the root sits on the corridor wall, local +X points out into the corridor,
    /// the plate hangs under a rail and is readable from both directions along the corridor.
    /// </summary>
    private static GameObject BuildRoomSign()
    {
        var root = new GameObject("RoomSign");
        var sign = root.AddComponent<RoomSign>();

        Box(root, "Rail", new Vector3(0.46f, 0.24f, 0), new Vector3(0.92f, 0.03f, 0.03f), "M_Metal");
        Box(root, "Plate", new Vector3(0.5f, 0.02f, 0), new Vector3(0.8f, 0.40f, 0.05f), "M_F_White");
        Box(root, "Accent", new Vector3(0.5f, -0.20f, 0), new Vector3(0.8f, 0.08f, 0.06f), "M_F_White");

        var rooms = new System.Collections.Generic.List<TMP_Text>();
        foreach ((string side, float z, float yaw) in new[] { ("Front", -0.03f, 0f), ("Back", 0.03f, 180f) })
            rooms.Add(SignText(root, side + "_Room", new Vector3(0.5f, RoomNumberY, z), yaw, RoomNumberSize, FontStyles.Bold, RoomNumberBox));

        var so = new SerializedObject(sign);
        SerializedProperty roomArr = so.FindProperty("roomTexts");
        roomArr.arraySize = rooms.Count;
        for (int i = 0; i < rooms.Count; i++)
            roomArr.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
        so.FindProperty("accent").objectReferenceValue = root.transform.Find("Accent").GetComponent<Renderer>();
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    // The room number fills the plate (centre y 0.02, 0.40 tall) above the accent strip.
    private const float RoomNumberY = 0.03f;
    private const float RoomNumberSize = 3f;
    private static readonly Vector2 RoomNumberBox = new(0.76f, 0.3f);

    /// <summary>
    /// Updates an existing RoomSign prefab in place (keeping object IDs, so the level instances stay linked):
    /// signs show the room number only, so the old patient-name lines go and the number is centred on the plate.
    /// </summary>
    private static void NumberOnlyRoomSign(GameObject root)
    {
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.name.EndsWith("_Name"))
            {
                Object.DestroyImmediate(t.gameObject);
                continue;
            }

            Vector3 p = t.transform.localPosition;
            t.transform.localPosition = new Vector3(p.x, RoomNumberY, p.z);
            t.fontSize = RoomNumberSize;
            ((RectTransform)t.transform).sizeDelta = RoomNumberBox;
        }
    }

    private static TMP_Text SignText(GameObject parent, string name, Vector3 position, float yaw, float size, FontStyles style, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0); // TMP reads from -Z; the back face is turned around
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = "000";
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.12f, 0.12f, 0.14f);
        ((RectTransform)go.transform).sizeDelta = box;
        return tmp;
    }

    // ---------------------------------------------------------------- tutorial marker

    private static GameObject BuildTutorialMarker()
    {
        var root = new GameObject("TutorialMarker");
        root.AddComponent<WorldMarker>();

        var arrow = new GameObject("Arrow");
        arrow.transform.SetParent(root.transform, false);
        arrow.transform.localRotation = Quaternion.Euler(0, 0, -90); // sprite points right -> down
        arrow.transform.localScale = Vector3.one * 0.12f;             // 512 px @ 100 ppu -> ~0.6 m
        var sr = arrow.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
        if (sr.sprite == null)
            Debug.LogError("LevelPropsBuilder: missing " + ArrowSpritePath);

        root.SetActive(false); // TutorialManager turns markers on per stage
        return root;
    }

    private static void ConfigureArrowSprite()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(ArrowSpritePath);
        if (importer == null || (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single))
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
    }

    // ---------------------------------------------------------------- helpers

    // ---------------------------------------------------------------- medical cart

    // The imported model's bounds (the push handle is on one side, so the box is off-centre in x).
    private static readonly Vector3 CartColliderCenter = new(-0.037f, 0.485f, 0.004f);
    private static readonly Vector3 CartColliderSize = new(0.83f, 0.97f, 0.52f);

    private static GameObject BuildMedicalCart()
    {
        MedicalCartModelBuilder.EnsureModel();

        var root = new GameObject("MedicalCart");
        LevelBuildKit.InstantiateModel(MedicalCartModelBuilder.ModelPath, root.transform, "Model");
        FitCartCollider(root);
        root.AddComponent<NurseInteractable>();
        var cart = root.AddComponent<MedicalCart>();

        var so = new SerializedObject(cart);
        so.FindProperty("containerName").stringValue = "Medical Cart";
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    /// <summary>Sizes the cart's collider to the model (also updates an existing prefab in place).</summary>
    private static void FitCartCollider(GameObject root)
    {
        BoxCollider col = root.GetComponent<BoxCollider>();
        if (col == null)
            col = root.AddComponent<BoxCollider>();
        col.center = CartColliderCenter;
        col.size = CartColliderSize;
    }

    private static void Save(GameObject root, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Level");
    }
}
