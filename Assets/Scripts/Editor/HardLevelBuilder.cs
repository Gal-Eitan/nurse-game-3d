using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static LevelBuildKit;

/// <summary>
/// Menu: Tools > Last Shift > Build Hard Level
/// Creates Assets/Scenes/Hard.unity (a copy of SampleScene, see LevelBuildKit) with the existing
/// Hard.obj building and Hard_Ceiling.obj. Refuses to run if Hard.unity already exists.
///
/// Layout (Hard.obj file space, metres, origin = SW corner, +Z = north):
///   N rooms    z 12.0-15.95, x 4.15-9.35 / 9.35-14.5 / 14.5-19.6       -> Rooms 401-403
///   W wing     x 0-4.15: z 9.65-13.1 -> Room 404 | z 6.55-9.65 -> Room 405 | z 3.1-6.55 -> Supply Room
///   E wing     x 19.6-23.85: z 8.6-13.1 -> Room 406 | z 4.35-8.6 -> break room (vending)
///   S rooms    z 0-3.1: x 2.3-6.7 / 6.7-10.65 empty | 10.65-13.1 entrance | 13.1-17.1 Wound Care | 17.1-21.75 empty
///   Ring corridor around a central station (x 6.6-17.0, z 5.25-9.85) -> Pharmacy cabinet
///   South entrance at x ~11.85 -> spawn, facing north
///
/// Hard is the busiest shift: six patients in three wings, every symptom, the shortest deadlines and
/// the biggest penalty, and supplies split THREE ways, so the nurse has to know (or follow the floor
/// lines to) the Pharmacy for pills, the Supply Room for fluids and Wound Care for dressings.
/// </summary>
public static class HardLevelBuilder
{
    public const string ScenePath = "Assets/Scenes/Hard.unity";
    public const string NavMeshAssetPath = "Assets/Scenes/Hard/NavMesh-Hard.asset";

    /// <summary>The front entrance in the south wall (file x from, to), closed by a door.</summary>
    public static readonly Vector2 EntranceOpening = new(11.33f, 12.37f);

    /// <summary>The medical cart, in the central station's north-east inside corner; drawers face south (file space; its back is against the wall).</summary>
    public static readonly CartSpot MedicalCartSpot = new(16.5f, 9.47f, 180f);

    public const string ShiftDuration = "7:00";
    public const float RequestDuration = 75f;
    public const float ExpiryPenalty = 15f;
    public static readonly string[] PharmacyItems = { "Paracetamol", "Antihistamine" };
    public static readonly string[] SupplyRoomItems = { "Water", "IVBag" };
    public static readonly string[] WoundCareItems = { "Bandage", "Disinfectant", "Ointment" };

    /// <summary>Patient-room doors (corridor face of the wall, direction into the corridor), file space.</summary>
    public static readonly RoomDoor[] RoomDoors =
    {
        new RoomDoor("Room 401", 7.3f, 11.85f, 0f, -1f),
        new RoomDoor("Room 402", 11.9f, 11.85f, 0f, -1f),
        new RoomDoor("Room 403", 16.7f, 11.85f, 0f, -1f),
        new RoomDoor("Room 404", 4.25f, 10.45f, 1f, 0f),  // west wing, doors onto the west corridor
        new RoomDoor("Room 405", 4.25f, 7.95f, 1f, 0f),
        new RoomDoor("Room 406", 19.5f, 10.4f, -1f, 0f),  // east wing, door onto the east corridor
    };

    [MenuItem("Tools/Last Shift/Build Hard Level")]
    public static void Build()
    {
        LevelContext ctx = BeginFromSampleScene(ScenePath, "Hard_Level");
        if (ctx == null)
            return;

        Building(ctx, "Hard.obj", "Hard_Ceiling.obj");
        Lights(ctx,
            P(6.8f, 14.0f), P(11.9f, 14.0f), P(17.0f, 14.0f),                  // north rooms
            P(2.1f, 11.4f), P(2.1f, 8.1f), P(2.1f, 4.8f),                      // west wing
            P(21.7f, 10.8f), P(21.7f, 6.5f),                                   // east wing
            P(4.5f, 1.6f), P(8.7f, 1.6f), P(11.9f, 1.6f), P(15.1f, 1.6f), P(19.4f, 1.6f), // south rooms
            P(7.5f, 10.9f), P(11.9f, 10.9f), P(16.3f, 10.9f),                  // north corridor
            P(5.4f, 7.5f), P(18.3f, 7.5f),                                     // west / east corridors
            P(7.5f, 4.2f), P(11.9f, 4.2f), P(16.3f, 4.2f),                     // south corridor
            P(9.5f, 7.5f), P(14.3f, 7.5f));                                    // station
        Spawn(ctx, P(11.85f, 1.2f), 0f);
        EntranceDoor(ctx.Level.transform, EntranceOpening.x, EntranceOpening.y);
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

        // Beds head-to-wall, clear of each room's door.
        Patient(ctx, "Room 401", "Ms. Goldberg", P(5.4f, 14.65f), Yaw(0f), settings);
        Patient(ctx, "Room 402", "Mr. Avraham", P(13.3f, 14.65f), Yaw(0f), settings);
        Patient(ctx, "Room 403", "Ms. Ben-David", P(18.4f, 14.65f), Yaw(0f), settings);
        Patient(ctx, "Room 404", "Mr. Klein", P(1.15f, 12.0f), Yaw(-90f), settings);
        Patient(ctx, "Room 405", "Ms. Sasson", P(1.15f, 8.9f), Yaw(-90f), settings);
        Patient(ctx, "Room 406", "Mr. Halevi", P(22.6f, 12.0f), Yaw(90f), settings);

        SupplyCloset(ctx, P(8.6f, 9.49f), Yaw(180f), Items(PharmacyItems), "PharmacyCloset", "Pharmacy");
        SupplyCloset(ctx, P(0.36f, 5.4f), Yaw(90f), Items(SupplyRoomItems), "SupplyRoomCloset", "Supply Room");
        SupplyCloset(ctx, P(15.1f, 0.36f), Yaw(0f), Items(WoundCareItems), "WoundCareCloset", "Wound Care");

        Vending(ctx, "VendingMachine_Food", P(23.33f, 6.0f), Yaw(-90f));
        Vending(ctx, "VendingMachine_Drink", P(23.33f, 7.0f), Yaw(-90f));

        RoomSigns(ctx.Scene, RoomDoors);
        Finish(ctx, ScenePath, NavMeshAssetPath);
        Debug.Log("Hard level built: " + ScenePath);
    }

    private static List<MedicalItemData> Items(IEnumerable<string> files)
    {
        var items = new List<MedicalItemData>();
        foreach (string f in files)
            items.Add(Load<MedicalItemData>($"Assets/Data/Items/{f}.asset"));
        return items;
    }
}
