// Hospital3D - builds Assets/Hospital3D/Prefabs/Hospital_Structure.prefab from the OBJ models.
// Menu: Tools > Hospital3D > Build Hospital Prefab   (also runs once automatically after import)
// Layout comes from the 2D floor plan: 40 m x 22 m, 1 unit = 1 m, origin = bottom-left corner of the plan.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hospital3D.EditorTools
{
    [InitializeOnLoad]
    public static class HospitalBuilder
    {
        struct P  { public string model, group, name; public float x, z, rot, sx, sy, sz; }
        struct B  { public string group, name, mat; public float x, y, z, w, h, d; public bool cyl; }
        struct Fl { public string name, mat; public float x0, z0, x1, z1; }

        const string Root = "Assets/Hospital3D";
        const string ModelsDir = Root + "/Models/";
        const string TexDir = Root + "/Textures/";
        const string MatDir = Root + "/Materials/";
        const string GenDir = Root + "/Generated/";
        const string PrefabDir = Root + "/Prefabs";
        const string PrefabPath = PrefabDir + "/Hospital_Structure.prefab";
        const float WallH = 3f;

        static readonly P[] Placements = new P[] {
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_0", x=1.727f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_1", x=5.382f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_2", x=9.036f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_3", x=12.691f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_4", x=16.345f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_5", x=20f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_6", x=23.655f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_7", x=27.309f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_8", x=30.964f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_9", x=34.618f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_North_10", x=38.273f, z=22f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_0", x=1.727f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_1", x=5.382f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_2", x=9.036f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_3", x=12.691f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_4", x=16.345f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_5", x=20f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_6", x=23.655f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_7", x=27.309f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_8", x=30.964f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_9", x=34.618f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_South_10", x=38.273f, z=0f, rot=0f, sx=0.914f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_A_0", x=0f, z=1.583f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_A_1", x=0f, z=4.75f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_A_2", x=0f, z=7.917f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_B_0", x=0f, z=14.083f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_B_1", x=0f, z=17.25f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_West_B_2", x=0f, z=20.417f, rot=90f, sx=0.792f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_0", x=40f, z=1.833f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_1", x=40f, z=5.5f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_2", x=40f, z=9.167f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_3", x=40f, z=12.833f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_4", x=40f, z=16.5f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Outer_East_5", x=40f, z=20.167f, rot=90f, sx=0.917f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_N_0", x=8f, z=14.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_N_1", x=8f, z=17.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_N_2", x=8f, z=20.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_S_0", x=8f, z=1.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_S_1", x=8f, z=4.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Lobby_S_2", x=8f, z=7.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x16_0", x=16f, z=14.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x16_1", x=16f, z=17.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x16_2", x=16f, z=20.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x24_0", x=24f, z=14.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x24_1", x=24f, z=17.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x24_2", x=24f, z=20.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x32_0", x=32f, z=14.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x32_1", x=32f, z=17.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_N_x32_2", x=32f, z=20.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x16_0", x=16f, z=1.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x16_1", x=16f, z=4.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x16_2", x=16f, z=7.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x22_0", x=22f, z=1.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x22_1", x=22f, z=4.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x22_2", x=22f, z=7.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x26_0", x=26f, z=1.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x26_1", x=26f, z=4.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x26_2", x=26f, z=7.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x32_0", x=32f, z=1.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x32_1", x=32f, z=4.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_Rooms_S_x32_2", x=32f, z=7.5f, rot=90f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrN_0_0", x=9f, z=13f, rot=0f, sx=0.5f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrN_1_0", x=16f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrN_2_0", x=24f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrN_3_0", x=32f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrN_4_0", x=39f, z=13f, rot=0f, sx=0.5f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_PatientRoom1", x=12f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_PatientRoom1", x=11.51f, z=13f, rot=90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_PatientRoom2", x=20f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_PatientRoom2", x=19.51f, z=13f, rot=90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_PatientRoom3", x=28f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_PatientRoom3", x=27.51f, z=13f, rot=90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_PatientRoom4", x=36f, z=13f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_PatientRoom4", x=35.51f, z=13f, rot=90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_0_0", x=8.5f, z=9f, rot=0f, sx=0.25f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_1_0", x=16f, z=9f, rot=0f, sx=0.5f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_2_0", x=21.5f, z=9f, rot=0f, sx=0.25f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_3_0", x=26.5f, z=9f, rot=0f, sx=0.25f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_4_0", x=32.5f, z=9f, rot=0f, sx=0.75f, sy=1f, sz=1f },
        new P{ model="Wall_Straight", group="Walls", name="Wall_CorrS_5_0", x=39f, z=9f, rot=0f, sx=0.5f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_Supply", x=19f, z=9f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_Supply", x=18.51f, z=9f, rot=-90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_Closet", x=24f, z=9f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_Closet", x=23.51f, z=9f, rot=-90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_Restroom", x=29f, z=9f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_Restroom", x=28.51f, z=9f, rot=-90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Wall_Doorway", group="Walls", name="Doorway_Staff", x=36f, z=9f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Door", group="Doors", name="Door_Staff", x=35.51f, z=9f, rot=-90f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Patient", group="Beds", name="Bed_Room1_A", x=9.7f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Empty", group="Beds", name="Bed_Room1_B", x=14.3f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Empty", group="Beds", name="Bed_Room2_A", x=17.7f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Empty", group="Beds", name="Bed_Room2_B", x=22.3f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Patient", group="Beds", name="Bed_Room3_A", x=25.7f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Empty", group="Beds", name="Bed_Room3_B", x=30.3f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Empty", group="Beds", name="Bed_Room4_A", x=33.7f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="Hospital_Bed_Patient", group="Beds", name="Bed_Room4_B", x=38.3f, z=20.85f, rot=0f, sx=1f, sy=1f, sz=1f },
        new P{ model="NPC_Cleaner", group="Characters", name="NPC_Cleaner", x=21.2f, z=10.2f, rot=-90f, sx=1f, sy=1f, sz=1f },
        };

        static readonly B[] Blocks = new B[] {
        new B{ group="Furniture", name="Reception_Desk", mat="F_Wood", x=3.8f, y=0.55f, z=4.8f, w=5.6f, h=1.1f, d=1.2f, cyl=false },
        new B{ group="Furniture", name="Reception_Chair", mat="F_Dark", x=3.8f, y=0.25f, z=3f, w=0.76f, h=0.5f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Waiting_Chair_1", mat="F_ChairBlue", x=1.8f, y=0.25f, z=20.4f, w=1.2f, h=0.5f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Waiting_Chair_2", mat="F_ChairBlue", x=3.2f, y=0.25f, z=20.4f, w=1.2f, h=0.5f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Waiting_Chair_3", mat="F_ChairBlue", x=4.6f, y=0.25f, z=20.4f, w=1.2f, h=0.5f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Waiting_Chair_4", mat="F_ChairBlue", x=6f, y=0.25f, z=20.4f, w=1.2f, h=0.5f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Coffee_Table", mat="F_LightWood", x=3.7f, y=0.2f, z=18.55f, w=2.6f, h=0.4f, d=0.9f, cyl=false },
        new B{ group="Furniture", name="Station_Counter_Front", mat="F_Wood", x=12f, y=0.55f, z=7.4f, w=6f, h=1.1f, d=1.2f, cyl=false },
        new B{ group="Furniture", name="Station_Counter_Left", mat="F_Wood", x=9.6f, y=0.55f, z=5.5f, w=1.2f, h=1.1f, d=5f, cyl=false },
        new B{ group="Furniture", name="Station_Counter_Right", mat="F_Wood", x=14.4f, y=0.55f, z=5.5f, w=1.2f, h=1.1f, d=5f, cyl=false },
        new B{ group="Furniture", name="Station_Monitor_1", mat="F_Dark", x=11.1f, y=1.275f, z=7.4f, w=1f, h=0.35f, d=0.7f, cyl=false },
        new B{ group="Furniture", name="Station_Monitor_2", mat="F_Dark", x=12.9f, y=1.275f, z=7.4f, w=1f, h=0.35f, d=0.7f, cyl=false },
        new B{ group="Furniture", name="Station_Chair_1", mat="F_Dark", x=11.1f, y=0.25f, z=5.8f, w=0.7f, h=0.5f, d=0.7f, cyl=true },
        new B{ group="Furniture", name="Station_Chair_2", mat="F_Dark", x=12.9f, y=0.25f, z=5.8f, w=0.7f, h=0.5f, d=0.7f, cyl=true },
        new B{ group="Furniture", name="Medicine_Cabinet", mat="F_White", x=12f, y=0.95f, z=0.8f, w=6f, h=1.9f, d=1.2f, cyl=false },
        new B{ group="Furniture", name="Supply_Shelf_W", mat="F_Wood", x=16.7f, y=1f, z=4.5f, w=0.8f, h=2f, d=7.8f, cyl=false },
        new B{ group="Furniture", name="Supply_Shelf_E", mat="F_Wood", x=21.3f, y=1f, z=4.5f, w=0.8f, h=2f, d=7.8f, cyl=false },
        new B{ group="Furniture", name="Supply_Shelf_S", mat="F_Wood", x=19f, y=1f, z=0.9f, w=3.2f, h=2f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Supply_Crate_1", mat="F_Crate", x=18.6f, y=0.4f, z=4.8f, w=0.8f, h=0.8f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Supply_Crate_2", mat="F_Crate", x=19.8f, y=0.4f, z=3.8f, w=0.8f, h=0.8f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Supply_Crate_3", mat="F_Crate", x=18.9f, y=0.4f, z=2.7f, w=0.8f, h=0.8f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Closet_Shelf", mat="F_Wood", x=24f, y=0.9f, z=0.7f, w=3.4f, h=1.8f, d=0.8f, cyl=false },
        new B{ group="Furniture", name="Closet_Sink", mat="F_White", x=22.75f, y=0.45f, z=6.5f, w=0.9f, h=0.9f, d=1.4f, cyl=false },
        new B{ group="Furniture", name="Mop_Bucket", mat="F_Yellow", x=25f, y=0.2f, z=4.4f, w=0.76f, h=0.4f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Restroom_Partition", mat="F_Grey", x=29f, y=1f, z=2.2f, w=0.1f, h=2f, d=4.4f, cyl=false },
        new B{ group="Furniture", name="Toilet_1", mat="F_White", x=27.5f, y=0.225f, z=1.35f, w=0.7f, h=0.45f, d=2.1f, cyl=false },
        new B{ group="Furniture", name="Toilet_2", mat="F_White", x=30.5f, y=0.225f, z=1.35f, w=0.7f, h=0.45f, d=2.1f, cyl=false },
        new B{ group="Furniture", name="Restroom_Sink_1", mat="F_White", x=26.6f, y=0.45f, z=7.3f, w=0.8f, h=0.9f, d=1.4f, cyl=false },
        new B{ group="Furniture", name="Restroom_Sink_2", mat="F_White", x=26.6f, y=0.45f, z=5.7f, w=0.8f, h=0.9f, d=1.4f, cyl=false },
        new B{ group="Furniture", name="Staff_Table", mat="F_Wood", x=36f, y=0.4f, z=4.6f, w=2.4f, h=0.8f, d=2.4f, cyl=true },
        new B{ group="Furniture", name="Staff_Chair_1", mat="F_Dark", x=37.308f, y=0.25f, z=3.292f, w=0.76f, h=0.5f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Staff_Chair_2", mat="F_Dark", x=34.692f, y=0.25f, z=3.292f, w=0.76f, h=0.5f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Staff_Chair_3", mat="F_Dark", x=34.692f, y=0.25f, z=5.908f, w=0.76f, h=0.5f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Staff_Chair_4", mat="F_Dark", x=37.308f, y=0.25f, z=5.908f, w=0.76f, h=0.5f, d=0.76f, cyl=true },
        new B{ group="Furniture", name="Coffee_Machine", mat="F_Dark", x=39.1f, y=0.6f, z=8f, w=1.2f, h=1.2f, d=1f, cyl=false },
        new B{ group="Furniture", name="Staff_Couch", mat="F_Teal", x=33.8f, y=0.4f, z=1.25f, w=2.8f, h=0.8f, d=1.7f, cyl=false },
        new B{ group="Furniture", name="Lockers", mat="F_Grey", x=39.4f, y=0.95f, z=3.5f, w=0.8f, h=1.9f, d=6f, cyl=false },
        new B{ group="Furniture", name="Elevator", mat="F_Metal", x=39f, y=1.3f, z=11f, w=1.6f, h=2.6f, d=3f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R1_A", mat="F_Wood", x=10.675f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R1_B", mat="F_Wood", x=13.325f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R2_A", mat="F_Wood", x=18.675f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R2_B", mat="F_Wood", x=21.325f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R3_A", mat="F_Wood", x=26.675f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R3_B", mat="F_Wood", x=29.325f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R4_A", mat="F_Wood", x=34.675f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        new B{ group="Furniture", name="Bedside_Table_R4_B", mat="F_Wood", x=37.325f, y=0.3f, z=20.825f, w=0.55f, h=0.6f, d=0.55f, cyl=false },
        };

        static readonly Fl[] Floors = new Fl[] {
        new Fl{ name="Floor_Lobby", mat="Floor_Tile", x0=0f, z0=0f, x1=8f, z1=22f },
        new Fl{ name="Floor_Corridor", mat="Floor_Tile", x0=8f, z0=9f, x1=40f, z1=13f },
        new Fl{ name="Floor_NurseStation", mat="Floor_Tile", x0=8f, z0=0f, x1=16f, z1=9f },
        new Fl{ name="Floor_Restroom", mat="Floor_Tile", x0=26f, z0=0f, x1=32f, z1=9f },
        new Fl{ name="Floor_PatientRooms", mat="Floor_Green", x0=8f, z0=13f, x1=40f, z1=22f },
        new Fl{ name="Floor_StaffRoom", mat="Floor_Green", x0=32f, z0=0f, x1=40f, z1=9f },
        new Fl{ name="Floor_SupplyCloset", mat="Floor_Rubber", x0=16f, z0=0f, x1=26f, z1=9f },
        };

        // ceiling light positions (x, z)
        static readonly float[,] LightPos = new float[,] {
        {10f, 11f},
        {14f, 11f},
        {18f, 11f},
        {22f, 11f},
        {26f, 11f},
        {30f, 11f},
        {34f, 11f},
        {4f, 17f},
        {4f, 6f},
        {12f, 17.4f},
        {20f, 17.4f},
        {28f, 17.4f},
        {36f, 17.4f},
        {12f, 4.5f},
        {19f, 4.5f},
        {24f, 4.5f},
        {29f, 4.5f},
        {36f, 4.5f},
        };

        static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color> {
        {"Skin", new Color(0.96f, 0.78f, 0.65f)},
        {"SkinShade", new Color(0.84f, 0.63f, 0.5f)},
        {"Hair_Brown", new Color(0.43f, 0.26f, 0.17f)},
        {"Hair_Dark", new Color(0.23f, 0.16f, 0.13f)},
        {"Eye", new Color(0.1f, 0.09f, 0.18f)},
        {"Mouth", new Color(0.8f, 0.4f, 0.42f)},
        {"Nurse_White", new Color(0.97f, 0.97f, 0.98f)},
        {"Nurse_Teal", new Color(0.18f, 0.67f, 0.67f)},
        {"Red", new Color(0.86f, 0.2f, 0.24f)},
        {"Shoe_White", new Color(0.93f, 0.94f, 0.96f)},
        {"Tights", new Color(0.9f, 0.93f, 0.96f)},
        {"Metal", new Color(0.55f, 0.58f, 0.64f)},
        {"Coverall", new Color(0.24f, 0.39f, 0.59f)},
        {"CoverallDark", new Color(0.15f, 0.26f, 0.42f)},
        {"Glove_Yellow", new Color(1f, 0.84f, 0.25f)},
        {"Boot", new Color(0.2f, 0.19f, 0.25f)},
        {"Cap_Blue", new Color(0.19f, 0.34f, 0.55f)},
        {"Mask_White", new Color(0.96f, 0.97f, 0.98f)},
        {"Strap", new Color(0.78f, 0.8f, 0.85f)},
        {"Wood", new Color(0.69f, 0.52f, 0.34f)},
        {"Mop_Strands", new Color(0.88f, 0.89f, 0.92f)},
        {"Wall_Paint", new Color(0.81f, 0.91f, 0.89f)},
        {"Wall_Wainscot", new Color(0.35f, 0.66f, 0.67f)},
        {"Wall_Rail", new Color(0.96f, 0.97f, 0.98f)},
        {"Wall_Base", new Color(0.26f, 0.28f, 0.34f)},
        {"Wall_Trim", new Color(0.96f, 0.97f, 0.98f)},
        {"Door_Wood", new Color(0.62f, 0.45f, 0.3f)},
        {"Door_Frame", new Color(0.93f, 0.94f, 0.96f)},
        {"Door_Handle", new Color(0.75f, 0.77f, 0.82f)},
        {"Bed_Frame", new Color(0.75f, 0.78f, 0.84f)},
        {"Bed_Dark", new Color(0.47f, 0.52f, 0.59f)},
        {"Mattress", new Color(0.95f, 0.96f, 0.98f)},
        {"Blanket_Blue", new Color(0.43f, 0.67f, 0.84f)},
        {"Blanket_Dark", new Color(0.31f, 0.52f, 0.72f)},
        {"Pillow", new Color(0.98f, 0.98f, 0.99f)},
        {"Gown", new Color(0.86f, 0.92f, 0.97f)},
        {"Wheel", new Color(0.24f, 0.26f, 0.31f)},
        {"Bulb_Glass", new Color(1f, 0.96f, 0.67f)},
        {"Bulb_Socket", new Color(0.59f, 0.62f, 0.68f)},
        {"Cord", new Color(0.35f, 0.38f, 0.43f)},
        {"Filament", new Color(0.84f, 0.59f, 0.16f)},
        {"Ceiling_Panel", new Color(0.92f, 0.93f, 0.94f)},
        {"Ceiling_Grid", new Color(0.65f, 0.68f, 0.73f)},
        {"F_Wood", new Color(0.59f, 0.41f, 0.25f)},
        {"F_DWood", new Color(0.43f, 0.28f, 0.17f)},
        {"F_Metal", new Color(0.55f, 0.58f, 0.64f)},
        {"F_White", new Color(0.9f, 0.93f, 0.96f)},
        {"F_Teal", new Color(0.18f, 0.67f, 0.67f)},
        {"F_ChairBlue", new Color(0.35f, 0.55f, 0.67f)},
        {"F_Dark", new Color(0.24f, 0.26f, 0.31f)},
        {"F_Yellow", new Color(1f, 0.84f, 0.25f)},
        {"F_Grey", new Color(0.75f, 0.78f, 0.84f)},
        {"F_Crate", new Color(0.75f, 0.59f, 0.39f)},
        {"F_LightWood", new Color(0.92f, 0.9f, 0.86f)},
        };

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        static Transform rootT;

        static HospitalBuilder()
        {
            EditorApplication.delayCall += AutoBuild;
        }

        static void AutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(PrefabPath)) return;
            if (SessionState.GetBool("Hospital3D.AutoBuilt", false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "Wall_Straight.obj") == null) return;
            SessionState.SetBool("Hospital3D.AutoBuilt", true);
            Build(false);
        }

        [MenuItem("Tools/Hospital3D/Build Hospital Prefab")]
        public static void BuildFromMenu()
        {
            Build(true);
        }

        public static void Build(bool interactive)
        {
            // make sure every model exists
            var needed = new HashSet<string>();
            foreach (var p in Placements) needed.Add(p.model);
            needed.Add("Ceiling_Tile_Panel");
            needed.Add("Ceiling_LightBulb");
            foreach (var m in needed)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + m + ".obj") == null)
                {
                    string msg = "Hospital3D: model not found: " + ModelsDir + m + ".obj  (copy the whole Hospital3D folder into Assets)";
                    Debug.LogError(msg);
                    if (interactive) EditorUtility.DisplayDialog("Hospital3D", msg, "OK");
                    return;
                }
            }

            EnsureFolder(PrefabDir);
            EnsureFolder(MatDir.TrimEnd('/'));
            EnsureFolder(GenDir.TrimEnd('/'));
            BuildMaterials();

            var root = new GameObject("Hospital_Structure");
            rootT = root.transform;
            groups.Clear();

            // ---- floors
            foreach (var f in Floors) MakeFloor(f, Group("Floors"));

            // ---- models from the plan (walls, doorways, doors, beds, cleaner)
            foreach (var p in Placements)
            {
                GameObject go = Place(p.model, Group(p.group), new Vector3(p.x, 0f, p.z), p.rot, new Vector3(p.sx, p.sy, p.sz), p.name);
                if (go == null) continue;
                switch (p.model)
                {
                    case "Wall_Straight":
                    case "Wall_Doorway":
                    case "Door":
                        AddMeshColliders(go);
                        break;
                    case "Hospital_Bed_Empty":
                    case "Hospital_Bed_Patient":
                        var bc = go.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 0.6f, 0f);
                        bc.size = new Vector3(0.98f, 1.1f, 2.1f);
                        break;
                    case "NPC_Cleaner":
                        var cc = go.AddComponent<CapsuleCollider>();
                        cc.center = new Vector3(0f, 0.9f, 0f);
                        cc.radius = 0.3f;
                        cc.height = 1.8f;
                        break;
                }
            }

            // ---- furniture (simple blocks)
            foreach (var b in Blocks)
            {
                var go = GameObject.CreatePrimitive(b.cyl ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                go.name = b.name;
                go.transform.SetParent(Group(b.group), false);
                go.transform.localPosition = new Vector3(b.x, b.y, b.z);
                go.transform.localScale = b.cyl ? new Vector3(b.w, b.h / 2f, b.w) : new Vector3(b.w, b.h, b.d);
                go.GetComponent<Renderer>().sharedMaterial = mats[b.mat];
            }

            // ---- ceiling (10 x 5.5 tiles of 4 m)
            Transform ceil = Group("Ceiling");
            for (int j = 0; j < 10; j++)
            {
                for (int i = 0; i < 6; i++)
                {
                    float zc = i < 5 ? 2f + 4f * i : 21f;
                    float sz = i < 5 ? 1f : 0.5f;
                    Place("Ceiling_Tile_Panel", ceil, new Vector3(2f + 4f * j, WallH, zc), 0f, new Vector3(1f, 1f, sz), "Ceil_" + j + "_" + i);
                }
            }

            // ---- light bulbs + real lights
            Transform lights = Group("Lights");
            for (int i = 0; i < LightPos.GetLength(0); i++)
            {
                float lx = LightPos[i, 0], lz = LightPos[i, 1];
                Place("Ceiling_LightBulb", lights, new Vector3(lx, WallH, lz), 0f, Vector3.one, "Bulb_" + i);
                var lg = new GameObject("PointLight_" + i);
                lg.transform.SetParent(lights, false);
                lg.transform.localPosition = new Vector3(lx, WallH - 0.55f, lz);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 7f;
                l.intensity = 1.3f;
                l.color = new Color(1f, 0.93f, 0.72f);
                l.shadows = LightShadows.None;
            }

            // ---- player spawn marker (lobby, facing the corridor)
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(Group("Spawn"), false);
            spawn.transform.localPosition = new Vector3(4f, 0f, 11f);
            spawn.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // ---- static flags for batching / baking
            foreach (var g in new[] { "Floors", "Walls", "Doors", "Furniture", "Ceiling" })
                if (groups.ContainsKey(g)) SetStatic(groups[g]);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Hospital3D: prefab created at " + PrefabPath);
            if (interactive && prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        // ------------------------------------------------------------------ helpers
        static Transform Group(string name)
        {
            Transform t;
            if (groups.TryGetValue(name, out t)) return t;
            var go = new GameObject(name);
            go.transform.SetParent(rootT, false);
            groups[name] = go.transform;
            return go.transform;
        }

        static GameObject Place(string model, Transform parent, Vector3 pos, float rotY, Vector3 scale, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + model + ".obj");
            if (asset == null) { Debug.LogError("Hospital3D: missing model " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            go.transform.localScale = scale;
            go.name = name;
            ApplyMaterials(go);
            return go;
        }

        static void ApplyMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    string n = arr[i].name.Replace(" (Instance)", "");
                    Material m;
                    if (mats.TryGetValue(n, out m)) { arr[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = arr;
            }
        }

        static void AddMeshColliders(GameObject go)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static void SetStatic(Transform t)
        {
            foreach (var tr in t.GetComponentsInChildren<Transform>(true)) tr.gameObject.isStatic = true;
        }

        static void MakeFloor(Fl f, Transform parent)
        {
            float w = f.x1 - f.x0, d = f.z1 - f.z0;
            var mesh = new Mesh();
            mesh.name = "Mesh_" + f.name;
            mesh.vertices = new Vector3[] { new Vector3(0, 0, 0), new Vector3(0, 0, d), new Vector3(w, 0, d), new Vector3(w, 0, 0) };
            mesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(0, d / 2f), new Vector2(w / 2f, d / 2f), new Vector2(w / 2f, 0) };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string mp = GenDir + f.name + ".asset";
            AssetDatabase.DeleteAsset(mp);
            AssetDatabase.CreateAsset(mesh, mp);

            var go = new GameObject(f.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(f.x0, 0f, f.z0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mats[f.mat];
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(w / 2f, -0.05f, d / 2f);
            bc.size = new Vector3(w, 0.1f, d);
        }

        // ------------------------------------------------------------------ materials
        static void BuildMaterials()
        {
            mats.Clear();
            foreach (var kv in Palette) mats[kv.Key] = GetMaterial(kv.Key, kv.Value, null);
            mats["Floor_Tile"] = GetMaterial("Floor_Tile", Color.white, PrepTexture("Floor_01_HospitalTile.png"));
            mats["Floor_Green"] = GetMaterial("Floor_Green", Color.white, PrepTexture("Floor_02_GreenLinoleum.png"));
            mats["Floor_Rubber"] = GetMaterial("Floor_Rubber", Color.white, PrepTexture("Floor_03_DarkRubber.png"));
            Material glass;
            if (mats.TryGetValue("Bulb_Glass", out glass))
            {
                glass.EnableKeyword("_EMISSION");
                glass.SetColor("_EmissionColor", new Color(1.2f, 1.0f, 0.5f));
                EditorUtility.SetDirty(glass);
            }
        }

        static Shader LitShader()
        {
            Shader s = null;
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null)
            {
                if (rp.GetType().Name.Contains("HD")) s = Shader.Find("HDRP/Lit");
                else s = Shader.Find("Universal Render Pipeline/Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        static Material GetMaterial(string name, Color c, Texture tex)
        {
            string path = MatDir + "M_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(LitShader());
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D PrepTexture(string file)
        {
            string path = TexDir + file;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            bool dirty = false;
            if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (dirty) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
