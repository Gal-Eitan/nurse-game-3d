using UnityEditor;
using UnityEngine;
using static LevelBuildKit;

/// <summary>
/// Menu: Tools > Last Shift > Build Easy Level
/// Creates Assets/Scenes/Easy.unity (a copy of SampleScene, see LevelBuildKit) with the existing
/// Easy.obj building and Easy_Ceiling.obj: 3 patients, a supply closet, a break room with food and
/// coffee vending machines, LevelSystems + GameplayHUD. No tutorial: the 5:00 shift starts at once
/// and patients request on their own. Refuses to run if Easy.unity already exists.
///
/// Layout (Easy.obj file space, metres, origin = SW corner, +Z = north):
///   N rooms    z 9.6-14.8: x 1.7-7.6 / 7.6-14.6 / 14.6-21.5 -> Rooms 201-203 (doors onto the corridor)
///   Corridor   z 8.2-9.6
///   W-North    x 0-5     z 4.1-8.2  (door on its east wall)  -> storage: supply closet
///   E-North    x 18.3-23 z 4.1-8.2  (door on its west wall)  -> break room: vending machines
///   W-South / E-South rooms                                   -> left empty
///   Hall       x 7.5-15.2 z 0-6 (south entrance)              -> spawn, facing north
///
/// Easy tuning (all Inspector fields, editable after building):
///   requests last 120 s (Tutorial 90), 10% Shift Penalty when one expires, 10-20 s between requests,
///   symptoms with a clear treatment (Headache, Fever, Dehydration, Bleeding Cut, Burn);
///   the closet stocks every item, so the player still reads what each one treats.
/// </summary>
public static class EasyLevelBuilder
{
    public const string ScenePath = "Assets/Scenes/Easy.unity";
    public const string NavMeshAssetPath = "Assets/Scenes/Easy/NavMesh-Easy.asset";

    /// <summary>The front entrance in the south wall (file x from, to), closed by a door.</summary>
    public static readonly Vector2 EntranceOpening = new(10.88f, 11.92f);

    /// <summary>The medical cart, against the corridor wall where Rooms 201 and 202 meet; drawers face the corridor (file space; its back is against the wall).</summary>
    public static readonly CartSpot MedicalCartSpot = new(7.6f, 9.17f, 180f);

    public const float RequestDuration = 120f;
    public const float ExpiryPenalty = 10f;
    public static readonly string[] SymptomIds = { "Headache", "Fever", "Dehydration", "BleedingCut", "Burn" };

    /// <summary>Patient-room doors (corridor face of the wall, direction into the corridor), file space.</summary>
    public static readonly RoomDoor[] RoomDoors =
    {
        new RoomDoor("Room 201", 6.0f, 9.45f, 0f, -1f),
        new RoomDoor("Room 202", 11.35f, 9.45f, 0f, -1f),
        new RoomDoor("Room 203", 17.1f, 9.45f, 0f, -1f),
    };

    [MenuItem("Tools/Last Shift/Build Easy Level")]
    public static void Build()
    {
        LevelContext ctx = BeginFromSampleScene(ScenePath, "Easy_Level");
        if (ctx == null)
            return;

        Building(ctx, "Easy.obj", "Easy_Ceiling.obj");
        Lights(ctx,
            P(4.6f, 12.2f), P(11.1f, 12.2f), P(18.0f, 12.2f),  // patient rooms
            P(4.0f, 8.9f), P(11.1f, 8.9f), P(18.0f, 8.9f),     // corridor
            P(2.5f, 6.2f), P(20.7f, 6.2f),                     // storage, break room
            P(2.5f, 2.0f), P(20.7f, 2.0f),                     // south rooms
            P(9.0f, 3.0f), P(13.5f, 3.0f),                     // hall
            P(6.2f, 4.0f), P(16.8f, 4.0f));                    // side hallways
        Spawn(ctx, P(11.4f, 1.6f), 0f);
        EntranceDoor(ctx.Level.transform, EntranceOpening.x, EntranceOpening.y);
        PlaceMedicalCart(ctx.Level.transform, MedicalCartSpot);

        SystemsAndHud(ctx, "5:00", startShiftAutomatically: true);

        var symptoms = new System.Collections.Generic.List<SymptomData>();
        foreach (string id in SymptomIds)
            symptoms.Add(Load<SymptomData>($"Assets/Data/Symptoms/{id}.asset"));

        var settings = new PatientSettings
        {
            Symptoms = symptoms,
            Urgency = Load<UrgencySettings>("Assets/Data/UrgencySettings.asset"),
            RequestDuration = RequestDuration,
            ExpiryPenalty = ExpiryPenalty,
            MinRequestInterval = 10f,
            MaxRequestInterval = 20f,
        };

        Patient(ctx, "Room 201", "Ms. Peretz", P(3.8f, 13.55f), Yaw(0f), settings);
        Patient(ctx, "Room 202", "Mr. Biton", P(9.5f, 13.55f), Yaw(0f), settings);
        Patient(ctx, "Room 203", "Ms. Azulay", P(19.3f, 13.55f), Yaw(0f), settings);

        var catalog = Load<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        SupplyCloset(ctx, P(0.36f, 6.6f), Yaw(90f), catalog.Items);       // west wall of storage, facing the door
        Vending(ctx, "VendingMachine_Food", P(22.55f, 6.0f), Yaw(-90f));   // east wall of the break room
        Vending(ctx, "VendingMachine_Drink", P(22.55f, 7.1f), Yaw(-90f));

        RoomSigns(ctx.Scene, RoomDoors);
        Finish(ctx, ScenePath, NavMeshAssetPath);
        Debug.Log("Easy level built: " + ScenePath);
    }
}
