using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static LevelBuildKit;

/// <summary>
/// Menu: Tools > Last Shift > Build Medium Co-op Level
/// Creates Assets/Scenes/MediumCoop.unity (a copy of SampleScene, see LevelBuildKit) with the co-op hospital
/// model (Assets/Hospital3D/Models/co op model/Medium_Coop.obj + Medium_Coop_Ceiling.obj), following
/// Blueprint.png in the same folder. Refuses to run if MediumCoop.unity already exists. The single-player
/// Medium level is not touched.
///
/// Layout (Medium_Coop.obj file space, metres, origin = SW corner, +Z = north; 36 x 28 m):
///   N rooms   z 21.28-28, x 0-6.09 / 6.19-12.18 / 12.28-17.72 / 17.82-23.82 / 23.92-29.91 / 30.01-36
///             -> blueprint "Patient 1-6" = Rooms 501-506 (doors onto the north corridor)
///   N corridor z 18.36-21.18, full width; it opens onto the open central hall (x 6.75-29.25)
///   W rooms   x 0-6.65 (doors on their east wall): Medication W z 12.86-18.26 | Supply room z 7.26-12.66 | Laundry z 0-7.06
///   E rooms   x 29.45-36 (doors on their west wall): Medication E | Laboratory | Storage (same z bands)
///   S rooms   z 0-4.57 (doors on their north wall): Break room x 10.07-16.79 | Pantry x 19.21-25.93
///   Entrance  x 17.25-18.75 in the south wall, between the break room and the pantry
///   Spawns    blueprint markers 1 and 2: (8.5, 2.5) by the break room and (27.5, 2.5) by the pantry
///
/// Gameplay placement (see multiplayer.md, "Level design"):
///   - Medication W stocks Medium's Pharmacy items and Medication E Medium's Supply Room items, so each half
///     of the building holds half of the treatments and the two nurses depend on each other (or hand items over).
///   - The break room has the coffee machine (wakefulness) and the pantry the food machine (hunger), one by
///     each spawn.
///   - One shared medical cart in the north corridor, between Rooms 503 and 504.
///   - Supply room, laundry, laboratory and storage stay empty, like Medium's empty rooms.
/// The model has no lintel over the entrance; the builder adds one so the closed door leaves no gap.
/// </summary>
public static class MediumCoopLevelBuilder
{
    public const string SceneName = "MediumCoop";
    public const string ScenePath = "Assets/Scenes/MediumCoop.unity";
    public const string NavMeshAssetPath = "Assets/Scenes/MediumCoop/NavMesh-MediumCoop.asset";
    public const string BuildingModel = "co op model/Medium_Coop.obj";
    public const string CeilingModel = "co op model/Medium_Coop_Ceiling.obj";

    /// <summary>The front entrance in the south wall (file x from, to), closed by a door.</summary>
    public static readonly Vector2 EntranceOpening = new(17.25f, 18.75f);

    /// <summary>Second spawn: blueprint marker 2. Marker 1 is the regular PlayerSpawn.</summary>
    public const string SecondSpawnName = "PlayerSpawn2";
    public static readonly Vector2 Spawn1 = new(8.5f, 2.5f);
    public static readonly Vector2 Spawn2 = new(27.5f, 2.5f);

    /// <summary>The shared medical cart, against the corridor wall where Rooms 503 and 504 meet; drawers face the corridor.</summary>
    public static readonly CartSpot MedicalCartSpot = new(17.77f, 20.9f, 180f);

    // Medium's baseline (MediumLevelBuilder); the co-op values live in MediumCoopGameConfig and the scene.
    public const string ShiftDuration = MediumLevelBuilder.ShiftDuration;
    public const float RequestDuration = MediumLevelBuilder.RequestDuration;
    public const float ExpiryPenalty = MediumLevelBuilder.ExpiryPenalty;
    public static readonly string[] MedicationWestItems = MediumLevelBuilder.PharmacyItems;
    public static readonly string[] MedicationEastItems = MediumLevelBuilder.SupplyRoomItems;

    private const float CorridorFace = 21.18f; // south face of the patient rooms' front wall
    private const float BedZ = 26.8f;          // head 0.2 m off the north wall (bed is 2 m long)
    private const float BedBesideDoor = 1.8f;  // bed centre, east of the door centre

    /// <summary>Door centres of the six patient rooms along the corridor (file x).</summary>
    private static readonly float[] PatientDoorX = { 3.05f, 9.14f, 14.95f, 20.77f, 26.86f, 32.95f };

    public static readonly RoomDoor[] RoomDoors = Doors();

    private static RoomDoor[] Doors()
    {
        var doors = new RoomDoor[PatientDoorX.Length];
        for (int i = 0; i < doors.Length; i++)
            doors[i] = new RoomDoor(Room(i), PatientDoorX[i], CorridorFace, 0f, -1f);
        return doors;
    }

    public static string Room(int index) => "Room " + (501 + index);

    [MenuItem("Tools/Last Shift/Build Medium Co-op Level")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Models + BuildingModel) == null)
        {
            Debug.LogError("Missing " + Models + BuildingModel);
            return;
        }

        EnsureGameConfig();
        LevelContext ctx = BeginFromSampleScene(ScenePath, "MediumCoop_Level");
        if (ctx == null)
            return;

        Building(ctx, BuildingModel, CeilingModel);
        Lights(ctx,
            P(3.05f, 24.6f), P(9.2f, 24.6f), P(15.0f, 24.6f), P(20.8f, 24.6f), P(26.9f, 24.6f), P(33.0f, 24.6f), // patient rooms
            P(6.0f, 19.8f), P(12.0f, 19.8f), P(18.0f, 19.8f), P(24.0f, 19.8f), P(30.0f, 19.8f),                   // north corridor
            P(11.0f, 15.0f), P(18.0f, 15.0f), P(25.0f, 15.0f),                                                   // central hall
            P(11.0f, 9.5f), P(18.0f, 9.5f), P(25.0f, 9.5f),
            P(8.4f, 3.0f), P(18.0f, 3.0f), P(27.6f, 3.0f),                                                       // south hall, entrance
            P(3.3f, 15.5f), P(3.3f, 10.0f), P(3.3f, 3.5f),                                                       // west rooms
            P(32.7f, 15.5f), P(32.7f, 10.0f), P(32.7f, 3.5f),                                                    // east rooms
            P(13.4f, 2.3f), P(22.6f, 2.3f));                                                                     // break room, pantry

        Spawn(ctx, P(Spawn1.x, Spawn1.y), 0f);
        var second = new GameObject(SecondSpawnName);
        second.transform.SetParent(ctx.Level.transform, false);
        second.transform.SetPositionAndRotation(P(Spawn2.x, Spawn2.y), Quaternion.identity);

        GameObject door = EntranceDoor(ctx.Level.transform, EntranceOpening.x, EntranceOpening.y);
        EntranceLintel(ctx.Level.transform, door);
        PlaceMedicalCart(ctx.Level.transform, MedicalCartSpot);

        SystemsAndHud(ctx, ShiftDuration, startShiftAutomatically: true);

        var catalog = Load<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        var settings = new PatientSettings
        {
            Symptoms = catalog.Symptoms,
            Urgency = Load<UrgencySettings>("Assets/Data/UrgencySettings.asset"),
            RequestDuration = RequestDuration,
            ExpiryPenalty = ExpiryPenalty,
            MinRequestInterval = 8f,
            MaxRequestInterval = 16f,
        };

        // Beds head-to-wall, beside each room's door. Names come from the patient JSON at runtime.
        for (int i = 0; i < PatientDoorX.Length; i++)
            Patient(ctx, Room(i), "Patient " + (i + 1), P(PatientDoorX[i] + BedBesideDoor, BedZ), Yaw(0f), settings);

        // Closets against the far wall of each medication room, facing its door.
        SupplyCloset(ctx, P(0.36f, 15.56f), Yaw(90f), Items(MedicationWestItems), "MedicationWestCloset", "Medication W");
        SupplyCloset(ctx, P(35.64f, 15.56f), Yaw(-90f), Items(MedicationEastItems), "MedicationEastCloset", "Medication E");

        // Coffee in the break room (west wall), food in the pantry (east wall).
        Vending(ctx, "VendingMachine_Drink", P(10.59f, 2.3f), Yaw(90f));
        Vending(ctx, "VendingMachine_Food", P(25.41f, 2.3f), Yaw(-90f));

        RoomSigns(ctx.Scene, RoomDoors);
        Finish(ctx, ScenePath, NavMeshAssetPath);
        Debug.Log("Medium co-op level built: " + ScenePath);
    }

    /// <summary>
    /// MediumCoopGameConfig: a copy of MediumGameConfig (same patient JSON, catalog and outcomes) so co-op
    /// balancing can be tuned without touching single-player Medium. Kept if it already exists.
    /// </summary>
    public static GameConfigSO EnsureGameConfig()
    {
        string path = GameConfigPath(SceneName);
        var existing = AssetDatabase.LoadAssetAtPath<GameConfigSO>(path);
        if (existing != null)
            return existing;

        if (!AssetDatabase.CopyAsset(GameConfigPath("Medium"), path))
        {
            Debug.LogError("Could not copy " + GameConfigPath("Medium") + " to " + path);
            return null;
        }
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<GameConfigSO>(path);
    }

    /// <summary>A wall-paint box over the entrance door, up to the 3 m ceiling (the model leaves this open).</summary>
    private static void EntranceLintel(Transform level, GameObject door)
    {
        Bounds d = door.GetComponentInChildren<Renderer>().bounds;
        foreach (Renderer r in door.GetComponentsInChildren<Renderer>())
            d.Encapsulate(r.bounds);

        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lintel.name = "EntranceLintel";
        lintel.transform.SetParent(level, false);
        float bottom = d.max.y, top = 3f;
        Vector3 left = P(EntranceOpening.y, 0f), right = P(EntranceOpening.x, 0f);
        lintel.transform.position = new Vector3((left.x + right.x) * 0.5f, (bottom + top) * 0.5f, 0f);
        lintel.transform.localScale = new Vector3(right.x - left.x, top - bottom, 0.2f);

        Material paint = ModelMaterial("Paint");
        if (paint != null)
            lintel.GetComponent<Renderer>().sharedMaterial = paint;
        GameObjectUtility.SetStaticEditorFlags(lintel, StaticEditorFlags.BatchingStatic);
    }

    private static Material ModelMaterial(string name)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Models + BuildingModel))
            if (o is Material m && m.name == name)
                return m;
        return null;
    }

    private static List<MedicalItemData> Items(IEnumerable<string> files)
    {
        var items = new List<MedicalItemData>();
        foreach (string f in files)
            items.Add(Load<MedicalItemData>($"Assets/Data/Items/{f}.asset"));
        return items;
    }
}
