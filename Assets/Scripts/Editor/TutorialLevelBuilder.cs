using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using static LevelBuildKit;

/// <summary>
/// Menu: Tools > Last Shift > Build Tutorial Level
/// Creates Assets/Scenes/Tutorial.unity as a COPY of SampleScene (see LevelBuildKit), then:
///  - places the existing Tutorial.obj building and Tutorial_Ceiling.obj, lights, spawn;
///  - 3 patient beds, a supply closet, food + drink vending machines, LevelSystems, GameplayHUD,
///    TutorialUI and a TutorialManager wired to all of them (the shift clock starts when the tutorial ends);
///  - bakes a NavMesh into its own asset (Assets/Scenes/Tutorial/NavMesh-Tutorial.asset).
/// Refuses to run if Tutorial.unity already exists, so manual edits are never overwritten.
///
/// Layout (Tutorial.obj file space, metres, origin = SW corner, +Z = north):
///   NW room  x 2.4-9.9   z 8.7-14.8  -> Room 101 (first tutorial patient)
///   N nook   x 9.9-12.3  z 8.7-14.8  -> vending machines (food, drink)
///   NE room  x 12.3-19.6 z 8.7-14.8  -> Room 102
///   W room   x 0-5.4     z 0-5.5     -> Room 103
///   E room   x 15.9-21.4 z 2.5-5.5   -> storage (supply closet)
///   Hall     x 5.4-15.9  z 0-5.5     -> spawn by the south entrance
/// </summary>
public static class TutorialLevelBuilder
{
    public const string ScenePath = "Assets/Scenes/Tutorial.unity";
    public const string NavMeshAssetPath = "Assets/Scenes/Tutorial/NavMesh-Tutorial.asset";

    /// <summary>The front entrance in the south wall (file x from, to), closed by a door.</summary>
    public static readonly Vector2 EntranceOpening = new(10.13f, 11.17f);

    /// <summary>The medical cart, in the corridor's north-west corner, between Room 101's wall and the wall beside Room 103; drawers face east (file space; its back is against the wall).</summary>
    public static readonly CartSpot MedicalCartSpot = new(5.78f, 8.15f, 90f);

    private static readonly string[] PatientNames = { "Mr. Cohen", "Ms. Levi", "Mr. Mizrahi" };

    /// <summary>Patient-room doors (corridor face of the wall, direction into the corridor), file space.</summary>
    public static readonly RoomDoor[] RoomDoors =
    {
        new RoomDoor("Room 101", 8.05f, 8.55f, 0f, -1f),  // NW room, door onto the corridor
        new RoomDoor("Room 102", 14.15f, 8.55f, 0f, -1f), // NE room
        new RoomDoor("Room 103", 5.5f, 3.1f, 1f, 0f),     // W room, door onto the hall
    };

    [MenuItem("Tools/Last Shift/Build Tutorial Level")]
    public static void Build()
    {
        LevelContext ctx = BeginFromSampleScene(ScenePath, "Tutorial_Level");
        if (ctx == null)
            return;

        Building(ctx, "Tutorial.obj", "Tutorial_Ceiling.obj");
        Lights(ctx,
            P(6.1f, 11.7f), P(11.1f, 11.7f), P(16.0f, 11.7f), // north rooms + nook
            P(4.0f, 6.7f), P(10.6f, 6.7f), P(17.5f, 6.7f),   // corridor
            P(2.7f, 2.7f), P(8.0f, 2.7f), P(13.2f, 2.7f),     // west room + hall
            P(18.6f, 4.0f), P(18.6f, 1.2f));                  // storage + SE room
        Spawn(ctx, P(10.65f, 1.6f), 0f);
        EntranceDoor(ctx.Level.transform, EntranceOpening.x, EntranceOpening.y);
        PlaceMedicalCart(ctx.Level.transform, MedicalCartSpot);

        SystemsAndHud(ctx, "5:00", startShiftAutomatically: false); // starts when the tutorial ends
        var tutorialUI = InstantiatePrefab("Assets/UI/HUD/TutorialUI.prefab", null).GetComponent<TutorialUI>();

        // ---------------------------------------------------------- patients
        var catalog = Load<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        var settings = new PatientSettings
        {
            Symptoms = catalog.Symptoms,
            TutorialSymptom = Load<SymptomData>("Assets/Data/Symptoms/Headache.asset"),
            Urgency = Load<UrgencySettings>("Assets/Data/UrgencySettings.asset"),
        };

        var patients = new List<BasePatient>
        {
            Patient(ctx, "Room 101", PatientNames[0], P(6.1f, 13.55f), Yaw(0f), settings),
            Patient(ctx, "Room 102", PatientNames[1], P(16.0f, 13.55f), Yaw(0f), settings),
            Patient(ctx, "Room 103", PatientNames[2], P(1.2f, 4.0f), Yaw(-90f), settings),
        };

        // ---------------------------------------------------------- storage + vending
        GameObject closet = SupplyCloset(ctx, P(20.85f, 4.0f), Yaw(-90f), catalog.Items);
        GameObject food = Vending(ctx, "VendingMachine_Food", P(10.6f, 14.25f), Yaw(180f));
        GameObject drink = Vending(ctx, "VendingMachine_Drink", P(11.6f, 14.25f), Yaw(180f));

        // ---------------------------------------------------------- tutorial
        var tutorialGo = new GameObject("Tutorial");
        var manager = tutorialGo.AddComponent<TutorialManager>();
        var markers = new GameObject("Markers");
        markers.transform.SetParent(tutorialGo.transform, false);

        GameObject patientMarker = Marker(markers.transform, "PatientMarker", patients[0].transform.position + Vector3.up * 2.2f);
        GameObject closetMarker = Marker(markers.transform, "SupplyMarker", closet.transform.position + Vector3.up * 2.3f);
        GameObject foodMarker = Marker(markers.transform, "FoodMarker", food.transform.position + Vector3.up * 2.4f);
        GameObject drinkMarker = Marker(markers.transform, "DrinkMarker", drink.transform.position + Vector3.up * 2.4f);

        var mso = new SerializedObject(manager);
        mso.FindProperty("tutorialUI").objectReferenceValue = tutorialUI;
        mso.FindProperty("patientArrow").objectReferenceValue = patientMarker;
        SetArray(mso.FindProperty("itemSpawnerArrows"), closetMarker);
        mso.FindProperty("foodArrow").objectReferenceValue = foodMarker;
        mso.FindProperty("drinkArrow").objectReferenceValue = drinkMarker;
        SetArray(mso.FindProperty("allPatients"), patients.ConvertAll(p => (Object)p).ToArray());
        mso.FindProperty("firstTutorialPatient").objectReferenceValue = patients[0];
        mso.ApplyModifiedPropertiesWithoutUndo();

        // After the tutorial the shift clock starts and patients request on their own (TutorialManager).
        // UnityEvent fields are null on components added from code until serialized; create them.
        var completedField = typeof(TutorialManager)
            .GetField("onTutorialCompleted", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var completed = (UnityEngine.Events.UnityEvent)completedField.GetValue(manager);
        if (completed == null)
        {
            completed = new UnityEngine.Events.UnityEvent();
            completedField.SetValue(manager, completed);
        }
        UnityEventTools.AddVoidPersistentListener(completed, ctx.Timer.StartTimer);
        // No Continue wiring: every tutorial stage ends by doing its task (TutorialManager).

        RoomSigns(ctx.Scene, RoomDoors);
        Finish(ctx, ScenePath, NavMeshAssetPath);
        Debug.Log("Tutorial level built: " + ScenePath);
    }

    private static GameObject Marker(Transform parent, string name, Vector3 position)
    {
        GameObject marker = InstantiatePrefab(LevelPropsBuilder.Folder + "/TutorialMarker.prefab", parent);
        marker.name = name;
        marker.transform.position = position;
        marker.SetActive(false);
        return marker;
    }
}
