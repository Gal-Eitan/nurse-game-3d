using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Shared building blocks for level builders (TutorialLevelBuilder, EasyLevelBuilder, ...).
/// A level is a COPY of SampleScene (which is never modified) with the old building removed, the old
/// HospitalUI kit UI hidden, a level model + ceiling, lights, spawn, LevelSystems, GameplayHUD,
/// patients, supply closets and vending machines, and its own baked NavMesh asset.
///
/// Layout coordinates are given in the level OBJ file's space (x right, z north, origin = SW corner).
/// Unity's OBJ importer negates X, so always place things with P(x, z) and Yaw(fileYaw).
/// </summary>
public static class LevelBuildKit
{
    public const string SourceScene = "Assets/Scenes/SampleScene.unity";
    public const string Models = "Assets/Hospital3D/Models/";

    public static Vector3 P(float x, float z, float y = 0f) => new Vector3(-x, y, z);
    public static float Yaw(float fileYaw) => -fileYaw;

    public sealed class LevelContext
    {
        public Scene Scene;
        public GameObject Level;
        public GameObject Nurse;
        public LightSettings LightTemplate;
        public PlayerStats Stats;
        public ShiftTimer Timer;
        public Transform PatientsRoot;
    }

    /// <summary>Optional per-patient settings; null values keep BasePatient's defaults.</summary>
    public sealed class PatientSettings
    {
        public IReadOnlyList<SymptomData> Symptoms;
        public SymptomData TutorialSymptom;
        public UrgencySettings Urgency;
        public float? RequestDuration;
        public float? ExpiryPenalty;
        public float? MinRequestInterval;
        public float? MaxRequestInterval;
    }

    // ================================================================ scene

    /// <summary>Copies SampleScene to scenePath and cleans the copy. Null if the level already exists.</summary>
    public static LevelContext BeginFromSampleScene(string scenePath, string levelRootName)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            Debug.LogError($"{scenePath} already exists. Delete or rename it first; level builders never overwrite a level.");
            return null;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return null;

        if (!AssetDatabase.CopyAsset(SourceScene, scenePath))
        {
            Debug.LogError("Could not copy " + SourceScene);
            return null;
        }

        var ctx = new LevelContext { Scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single) };

        GameObject oldBuilding = FindRoot(ctx.Scene, "Hospital_Structure");
        if (oldBuilding != null)
        {
            Light sample = oldBuilding.GetComponentInChildren<Light>(true);
            if (sample != null) ctx.LightTemplate = LightSettings.From(sample);
            Object.DestroyImmediate(oldBuilding);
        }

        SetRootActive(ctx.Scene, "Canvas", false);               // old HospitalUI kit panels
        SetRootActive(ctx.Scene, "MedicineCabinetPanel", false); // stray kit panel (outside any Canvas)

        ctx.Level = new GameObject(levelRootName);
        ctx.Nurse = FindRoot(ctx.Scene, "NurseFPS");
        return ctx;
    }

    public static void Building(LevelContext ctx, string buildingModel, string ceilingModel)
    {
        GameObject building = InstantiateModel(Models + buildingModel, ctx.Level.transform, "Building");
        foreach (MeshFilter mf in building.GetComponentsInChildren<MeshFilter>())
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        foreach (Transform t in building.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        GameObject ceiling = InstantiateModel(Models + ceilingModel, ctx.Level.transform, "Ceiling");
        foreach (Transform t in ceiling.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
    }

    /// <summary>Point lights 2.7 m up with the existing ceiling bulb model.</summary>
    public static void Lights(LevelContext ctx, params Vector3[] points)
    {
        var lights = new GameObject("Lights");
        lights.transform.SetParent(ctx.Level.transform, false);
        GameObject bulbModel = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Ceiling_LightBulb.obj");

        for (int i = 0; i < points.Length; i++)
        {
            var go = new GameObject("CeilingLight_" + i);
            go.transform.SetParent(lights.transform, false);
            go.transform.position = points[i] + Vector3.up * 2.7f;
            ctx.LightTemplate.ApplyTo(go.AddComponent<Light>());

            if (bulbModel != null)
            {
                var bulb = (GameObject)PrefabUtility.InstantiatePrefab(bulbModel, go.transform);
                bulb.transform.localPosition = new Vector3(0, 0.3f, 0); // hang from the 3 m ceiling
            }
        }
    }

    public static void Spawn(LevelContext ctx, Vector3 position, float yaw)
    {
        var spawn = new GameObject("PlayerSpawn");
        spawn.transform.SetParent(ctx.Level.transform, false);
        spawn.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

        if (ctx.Nurse != null)
            ctx.Nurse.transform.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
    }

    public const string EntranceDoorName = "EntranceDoor";
    private const float EntranceDoorColliderDepth = 0.2f; // as thick as the wall, so the door is as solid

    /// <summary>
    /// A closed front door (the Door model, stretched to the opening's width) in the level's entrance,
    /// which otherwise opens onto the void; the lintel above it is part of the level model.
    /// openingFrom/openingTo: the opening's ends along the south wall (z = 0), in OBJ file x.
    /// Replaces an existing EntranceDoor, so it can be re-run on existing levels.
    /// </summary>
    public static GameObject EntranceDoor(Transform level, float openingFrom, float openingTo)
    {
        Transform old = level.Find(EntranceDoorName);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        GameObject door = InstantiateModel(Models + "Door.obj", level, EntranceDoorName);
        door.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        door.transform.localScale = Vector3.one;

        // Measure the model as imported, then stretch and move it to fill the opening exactly.
        Bounds model = RendererBounds(door);
        Vector3 left = P(openingTo, 0f), right = P(openingFrom, 0f); // file x grows west in Unity
        float width = right.x - left.x;
        door.transform.localScale = new Vector3(width / model.size.x, 1f, 1f);
        Bounds stretched = RendererBounds(door);
        door.transform.position = new Vector3(left.x - stretched.min.x, 0f, left.z - stretched.center.z);

        Bounds placed = RendererBounds(door);
        var box = door.AddComponent<BoxCollider>();
        box.center = door.transform.InverseTransformPoint(placed.center);
        box.size = new Vector3(placed.size.x / door.transform.lossyScale.x, placed.size.y, EntranceDoorColliderDepth);

        foreach (Transform t in door.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        return door;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    public const string MedicalCartName = "MedicalCart";

    /// <summary>Where a level's medical cart stands: file-space position and yaw, like every other placement.</summary>
    public readonly struct CartSpot
    {
        public readonly float X, Z, FileYaw;

        public CartSpot(float x, float z, float fileYaw)
        {
            X = x;
            Z = z;
            FileYaw = fileYaw;
        }

        public Vector3 Position => P(X, Z);
        public float UnityYaw => Yaw(FileYaw);
    }

    /// <summary>
    /// The level's medical cart (Build Level Props' MedicalCart prefab, empty at the start of the shift).
    /// Replaces an existing one, so it can be re-run on existing levels.
    /// </summary>
    public static GameObject PlaceMedicalCart(Transform level, CartSpot spot)
    {
        Transform old = level.Find(MedicalCartName);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        GameObject cart = InstantiatePrefab(LevelPropsBuilder.Folder + "/" + MedicalCartName + ".prefab", level);
        cart.name = MedicalCartName;
        cart.transform.SetPositionAndRotation(spot.Position, Quaternion.Euler(0f, spot.UnityYaw, 0f));
        return cart;
    }

    /// <summary>LevelSystems (stats, shift timer, tracker, end-of-shift flow), GameplayHUD and an EventSystem.</summary>
    public static void SystemsAndHud(LevelContext ctx, string shiftDuration, bool startShiftAutomatically)
    {
        GameObject systems = InstantiatePrefab(LevelPropsBuilder.Folder + "/LevelSystems.prefab", null);
        ctx.Stats = systems.GetComponent<PlayerStats>();
        ctx.Timer = systems.GetComponent<ShiftTimer>();
        SetProps(ctx.Timer, ("shiftDuration", shiftDuration), ("startAutomatically", startShiftAutomatically));

        InstantiatePrefab("Assets/UI/HUD/GameplayHUD.prefab", null);

        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        PatientRoster(ctx.Scene.name);
    }

    /// <summary>Where a level's GameConfigSO lives (its patient JSON sits next to it).</summary>
    public static string GameConfigPath(string level) => $"Assets/Data/Levels/{level}GameConfig.asset";

    /// <summary>
    /// The level's PatientRoster (root object "PatientRoster"), pointed at the level's GameConfigSO.
    /// Reuses an existing roster, so it is safe to run on a built level.
    /// </summary>
    public static PatientRoster PatientRoster(string level)
    {
        var roster = Object.FindAnyObjectByType<PatientRoster>(FindObjectsInactive.Include);
        if (roster == null)
            roster = new GameObject("PatientRoster").AddComponent<PatientRoster>();

        var config = AssetDatabase.LoadAssetAtPath<GameConfigSO>(GameConfigPath(level));
        if (config == null)
            Debug.LogWarning($"No GameConfigSO at {GameConfigPath(level)}; assign one to the PatientRoster.");

        SetProps(roster, ("config", config));
        return roster;
    }

    // ================================================================ content

    public static BasePatient Patient(LevelContext ctx, string room, string patientName, Vector3 position, float yaw, PatientSettings settings)
    {
        if (ctx.PatientsRoot == null)
        {
            var root = new GameObject("Patients");
            root.transform.SetParent(ctx.Level.transform, false);
            ctx.PatientsRoot = root.transform;
        }

        var roomGo = new GameObject(room);
        roomGo.transform.SetParent(ctx.PatientsRoot, false);

        GameObject bed = InstantiatePrefab("Assets/Hospital3D/Prefabs/Bed.prefab", roomGo.transform);
        bed.name = "Bed";
        bed.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        SetProps(bed.GetComponent<SetPatientScript>(), ("isOccupied", true));

        bed.AddComponent<NurseInteractable>();
        var patient = bed.AddComponent<BasePatient>();
        bed.AddComponent<PatientTreatmentReceiver>();

        var so = new SerializedObject(patient);
        so.FindProperty("patientName").stringValue = patientName;
        so.FindProperty("tutorialSymptom").objectReferenceValue = settings.TutorialSymptom;
        so.FindProperty("urgencySettings").objectReferenceValue = settings.Urgency;
        if (settings.RequestDuration.HasValue) so.FindProperty("requestDuration").floatValue = settings.RequestDuration.Value;
        if (settings.ExpiryPenalty.HasValue) so.FindProperty("expiryPenalty").floatValue = settings.ExpiryPenalty.Value;
        if (settings.MinRequestInterval.HasValue) so.FindProperty("minRequestInterval").floatValue = settings.MinRequestInterval.Value;
        if (settings.MaxRequestInterval.HasValue) so.FindProperty("maxRequestInterval").floatValue = settings.MaxRequestInterval.Value;

        SerializedProperty pool = so.FindProperty("possibleSymptoms");
        pool.arraySize = settings.Symptoms.Count;
        for (int i = 0; i < settings.Symptoms.Count; i++)
        {
            pool.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue = settings.Symptoms[i];
            pool.GetArrayElementAtIndex(i).FindPropertyRelative("weight").floatValue = 1f;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        InstantiatePrefab("Assets/UI/HUD/PatientBubble.prefab", bed.transform); // places itself above the bed
        return patient;
    }

    public static GameObject SupplyCloset(LevelContext ctx, Vector3 position, float yaw, IEnumerable<MedicalItemData> items,
        string objectName = "SupplyCloset", string displayName = "Supply Closet")
    {
        var closet = new GameObject(objectName);
        closet.transform.SetParent(ctx.Level.transform, false);
        closet.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        InstantiateModel(Models + "item_models/LastShift_Medical/closet_stocked.obj", closet.transform, "Model");

        var col = closet.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.9f, 0);
        col.size = new Vector3(0.9f, 1.8f, 0.42f);
        closet.AddComponent<NurseInteractable>();
        var container = closet.AddComponent<MedicalContainer>();

        var so = new SerializedObject(container);
        so.FindProperty("containerName").stringValue = displayName;
        SetArray(so.FindProperty("availableItems"), new List<MedicalItemData>(items).ConvertAll(i => (Object)i).ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();
        return closet;
    }

    /// <summary>A vending machine prefab wired with the existing script: [E] -> VendingMachine.Interact(PlayerStats).</summary>
    public static GameObject Vending(LevelContext ctx, string prefabName, Vector3 position, float yaw)
    {
        GameObject machine = InstantiatePrefab(LevelPropsBuilder.Folder + "/" + prefabName + ".prefab", ctx.Level.transform);
        machine.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

        var interactable = machine.GetComponent<NurseInteractable>();
        var vending = machine.GetComponent<VendingMachine>();
        if (interactable.onInteract == null)
            interactable.onInteract = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddObjectPersistentListener<PlayerStats>(interactable.onInteract, vending.Interact, ctx.Stats);
        return machine;
    }

    // ================================================================ room signs

    /// <summary>
    /// A patient room's door: centre on the CORRIDOR face of its wall, and the direction from the wall
    /// into the corridor, both in OBJ file space (like P / Yaw).
    /// </summary>
    public readonly struct RoomDoor
    {
        public readonly string Room;
        public readonly float X, Z, NormalX, NormalZ;

        public RoomDoor(string room, float x, float z, float normalX, float normalZ)
        {
            Room = room; X = x; Z = z; NormalX = normalX; NormalZ = normalZ;
        }
    }

    private const float SignHeight = 2.2f;      // plate centre; the nurse's eyes are at 1.6 m
    public const float SignBesideDoor = 0.62f; // from door centre along the wall, so it never hangs in the doorway

    /// <summary>Mounts (or re-mounts) the room's projecting sign beside its door and binds it to the patient.</summary>
    public static GameObject MountRoomSign(Transform room, BasePatient patient, RoomDoor door)
    {
        Transform existing = room.Find("RoomSign");
        GameObject sign = existing != null
            ? existing.gameObject
            : InstantiatePrefab(LevelPropsBuilder.Folder + "/RoomSign.prefab", room);
        sign.name = "RoomSign";

        Vector3 intoCorridor = new Vector3(-door.NormalX, 0f, door.NormalZ).normalized; // file -> Unity
        Vector3 alongWall = Vector3.Cross(intoCorridor, Vector3.up);
        sign.transform.SetPositionAndRotation(
            P(door.X, door.Z) + alongWall * SignBesideDoor + Vector3.up * SignHeight,
            Quaternion.LookRotation(alongWall, Vector3.up)); // local +X = intoCorridor

        var component = sign.GetComponent<global::RoomSign>();
        var so = new SerializedObject(component);
        so.FindProperty("patient").objectReferenceValue = patient;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Show the room number in the editor too (recorded as instance overrides). Signs show numbers only.
        string number = global::RoomSign.RoomNumber(patient.RoomName);
        foreach (TMPro.TMP_Text t in sign.GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            var tso = new SerializedObject(t);
            tso.FindProperty("m_text").stringValue = number;
            tso.ApplyModifiedPropertiesWithoutUndo();
        }

        // Drop overrides left on objects the prefab no longer has (the old patient-name lines).
        if (PrefabUtility.IsPartOfPrefabInstance(sign))
            PrefabUtility.RemoveUnusedOverrides(new[] { sign }, InteractionMode.AutomatedAction);
        return sign;
    }

    /// <summary>Signs for every listed patient room in an open level (rooms live under "Patients/&lt;Room&gt;").</summary>
    public static int RoomSigns(Scene scene, IEnumerable<RoomDoor> doors)
    {
        int placed = 0;
        foreach (RoomDoor door in doors)
        {
            Transform room = FindPatientRoom(scene, door.Room);
            BasePatient patient = room != null ? room.GetComponentInChildren<BasePatient>(true) : null;
            if (patient == null)
            {
                Debug.LogWarning($"{scene.name}: no patient room '{door.Room}' for a sign.");
                continue;
            }

            MountRoomSign(room, patient, door);
            placed++;
        }
        return placed;
    }

    private static Transform FindPatientRoom(Scene scene, string room)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == room && t.parent != null && t.parent.name == "Patients")
                    return t;
        return null;
    }

    // ================================================================ finish

    /// <summary>Bakes the NavMesh into its own asset, saves the scene and adds it to Build Settings.</summary>
    public static void Finish(LevelContext ctx, string scenePath, string navMeshAssetPath)
    {
        BakeNavMesh(ctx, navMeshAssetPath);
        WayfindingPainter.Paint(ctx.Scene); // routes come from the NavMesh, so after the bake
        EditorSceneManager.MarkSceneDirty(ctx.Scene);
        EditorSceneManager.SaveScene(ctx.Scene);
        AddToBuildSettings(scenePath);
    }

    private static void BakeNavMesh(LevelContext ctx, string assetPath) => BakeNavMesh(ctx.Nurse, assetPath);

    /// <summary>
    /// Re-bakes an existing level's NavMesh (after its walls changed). The new bake replaces the
    /// previous NavMesh asset at the same path, as Unity's own Bake button does.
    /// </summary>
    public static void RebakeNavMesh(Scene scene, string assetPath)
    {
        NurseFPSController nurse = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<NurseFPSController>(true)).FirstOrDefault();
        BakeNavMesh(nurse != null ? nurse.gameObject : null, assetPath);
    }

    private static void BakeNavMesh(GameObject nurseObject, string assetPath)
    {
        NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (surface == null)
        {
            Debug.LogWarning("No NavMeshSurface in the scene; click-to-move and NPCs won't path.");
            return;
        }

        // The copy still points at SampleScene's NavMesh asset: detach it so it is never touched.
        surface.RemoveData();
        surface.navMeshData = null;

        bool nurseWasActive = nurseObject != null && nurseObject.activeSelf;
        if (nurseObject != null) nurseObject.SetActive(false); // its CharacterController would carve a hole at the spawn
        surface.BuildNavMesh();
        if (nurseObject != null) nurseObject.SetActive(nurseWasActive);

        string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
        AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        EditorUtility.SetDirty(surface);
    }

    public static void AddToBuildSettings(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path))
            return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
    }

    // ================================================================ helpers

    public struct LightSettings
    {
        public float Intensity, Range;
        public Color Color;
        public LightShadows Shadows;
        public bool Valid;

        public static LightSettings From(Light l) =>
            new LightSettings { Intensity = l.intensity, Range = l.range, Color = l.color, Shadows = l.shadows, Valid = true };

        public void ApplyTo(Light l)
        {
            l.type = LightType.Point;
            l.intensity = Valid ? Intensity : 1.2f;
            l.range = Valid ? Range : 7f;
            l.color = Valid ? Color : new Color(1f, 0.96f, 0.88f);
            l.shadows = Valid ? Shadows : LightShadows.None;
        }
    }

    public static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name)
                return root;
        return null;
    }

    private static void SetRootActive(Scene scene, string name, bool active)
    {
        GameObject go = FindRoot(scene, name);
        if (go != null) go.SetActive(active);
    }

    public static GameObject InstantiateModel(string modelPath, Transform parent, string name)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            Debug.LogError("Missing model " + modelPath);
            var empty = new GameObject(name);
            empty.transform.SetParent(parent, false);
            return empty;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.name = name;
        return go;
    }

    public static GameObject InstantiatePrefab(string path, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
            throw new System.InvalidOperationException("Missing prefab " + path + " (run the Last Shift builders first).");
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    public static void SetProps(Object target, params (string field, object value)[] values)
    {
        var so = new SerializedObject(target);
        foreach ((string field, object value) in values)
        {
            SerializedProperty p = so.FindProperty(field);
            if (value is bool b) p.boolValue = b;
            else if (value is string s) p.stringValue = s;
            else if (value is float f) p.floatValue = f;
            else if (p.propertyType == SerializedPropertyType.ObjectReference) p.objectReferenceValue = value as Object;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetArray(SerializedProperty array, params Object[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    public static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new System.InvalidOperationException("Missing asset " + path);
        return asset;
    }
}
