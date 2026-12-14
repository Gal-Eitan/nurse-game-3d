using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static LevelBuildKit;

/// <summary>
/// Menu: Tools > Last Shift > Build Medium Level
/// Creates Assets/Scenes/Medium.unity (a copy of SampleScene, see LevelBuildKit) with the existing
/// Medium.obj building and Medium_Ceiling.obj. Refuses to run if Medium.unity already exists.
///
/// Layout (Medium.obj file space, metres, origin = SW corner, +Z = north):
///   N rooms   z 11.0-15.65, x 1.65-7.1 / 7.1-12.35 / 12.35-17.65 / 17.65-23.1 -> Rooms 301-304
///   N corridor z 8.6-10.9
///   W rooms   x 0-4.65: z 6.9-10.15 -> Room 305 | z 3.6-6.9 empty | z 0-3.6 -> Supply Room
///   E rooms   x 19.35-23.85: z 4.55-8.6 -> break room (vending) | z 0-4.55 empty
///   Station   x 7.7-16.45 z 2.55-8.0, open on all four sides -> Pharmacy cabinet
///   South entrance at x ~12.15 -> spawn, facing north
///
/// Medium is harder than Easy: five patients spread over two wings, all symptoms, shorter deadlines,
/// a slightly bigger penalty, and supplies SPLIT between the Pharmacy (pills and creams, in the central
/// station) and the Supply Room (fluids and wound care, south-west), so knowing where to go matters.
/// </summary>
public static class MediumLevelBuilder
{
    public const string ScenePath = "Assets/Scenes/Medium.unity";
    public const string NavMeshAssetPath = "Assets/Scenes/Medium/NavMesh-Medium.asset";

    /// <summary>The front entrance in the south wall (file x from, to), closed by a door.</summary>
    public static readonly Vector2 EntranceOpening = new(11.63f, 12.67f);

    /// <summary>The medical cart, against the corridor wall where Rooms 302 and 303 meet; drawers face the corridor (file space; its back is against the wall).</summary>
    public static readonly CartSpot MedicalCartSpot = new(12.35f, 10.62f, 180f);

    public const string ShiftDuration = "6:00";
    public const float RequestDuration = 90f;
    public const float ExpiryPenalty = 12f;
    public static readonly string[] PharmacyItems = { "Paracetamol", "Antihistamine", "Ointment" };
    public static readonly string[] SupplyRoomItems = { "Water", "IVBag", "Bandage", "Disinfectant" };

    /// <summary>Patient-room doors (corridor face of the wall, direction into the corridor), file space.</summary>
    public static readonly RoomDoor[] RoomDoors =
    {
        new RoomDoor("Room 301", 5.55f, 10.9f, 0f, -1f),
        new RoomDoor("Room 302", 9.85f, 10.9f, 0f, -1f),
        new RoomDoor("Room 303", 14.9f, 10.9f, 0f, -1f),
        new RoomDoor("Room 304", 19.25f, 10.9f, 0f, -1f),
        new RoomDoor("Room 305", 4.75f, 8.1f, 1f, 0f),   // west wing, door onto the west hall
    };

    [MenuItem("Tools/Last Shift/Build Medium Level")]
    public static void Build()
    {
        LevelContext ctx = BeginFromSampleScene(ScenePath, "Medium_Level");
        if (ctx == null)
            return;

        Building(ctx, "Medium.obj", "Medium_Ceiling.obj");
        Lights(ctx,
            P(4.4f, 13.3f), P(9.7f, 13.3f), P(15.0f, 13.3f), P(20.4f, 13.3f), // patient rooms
            P(6.0f, 9.7f), P(12.0f, 9.7f), P(18.0f, 9.7f),                     // north corridor
            P(2.3f, 8.5f), P(2.3f, 5.2f), P(2.3f, 1.8f),                       // west rooms
            P(21.6f, 6.5f), P(21.6f, 2.2f),                                    // east rooms
            P(10.0f, 5.3f), P(14.0f, 5.3f),                                    // station
            P(6.1f, 1.3f), P(12.1f, 1.3f), P(18.0f, 1.3f),                     // south hall
            P(6.1f, 5.3f), P(18.0f, 5.3f));                                    // side halls
        Spawn(ctx, P(12.15f, 1.2f), 0f);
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
        Patient(ctx, "Room 301", "Mr. Friedman", P(3.3f, 14.45f), Yaw(0f), settings);
        Patient(ctx, "Room 302", "Ms. Katz", P(11.2f, 14.45f), Yaw(0f), settings);
        Patient(ctx, "Room 303", "Mr. Dahan", P(16.4f, 14.45f), Yaw(0f), settings);
        Patient(ctx, "Room 304", "Ms. Ohana", P(21.5f, 14.45f), Yaw(0f), settings);
        Patient(ctx, "Room 305", "Mr. Shapiro", P(1.15f, 9.2f), Yaw(-90f), settings);

        SupplyCloset(ctx, P(7.96f, 3.6f), Yaw(90f), Items(PharmacyItems), "PharmacyCloset", "Pharmacy");
        SupplyCloset(ctx, P(2.3f, 3.24f), Yaw(180f), Items(SupplyRoomItems), "SupplyRoomCloset", "Supply Room");

        Vending(ctx, "VendingMachine_Food", P(23.33f, 5.5f), Yaw(-90f));
        Vending(ctx, "VendingMachine_Drink", P(23.33f, 6.5f), Yaw(-90f));

        RoomSigns(ctx.Scene, RoomDoors);
        Finish(ctx, ScenePath, NavMeshAssetPath);
        Debug.Log("Medium level built: " + ScenePath);
    }

    private static List<MedicalItemData> Items(IEnumerable<string> files)
    {
        var items = new List<MedicalItemData>();
        foreach (string f in files)
            items.Add(Load<MedicalItemData>($"Assets/Data/Items/{f}.asset"));
        return items;
    }
}
