HOSPITAL3D  -  3D hospital structure for Unity (1 unit = 1 meter, 40 m x 22 m)

HOW TO USE
1. Copy the whole "Hospital3D" folder into your project's Assets folder.
2. Wait for Unity to import. The prefab is built automatically:
      Assets/Hospital3D/Prefabs/Hospital_Structure.prefab
   If it does not appear, use the menu:  Tools > Hospital3D > Build Hospital Prefab
3. Drag Hospital_Structure.prefab into your scene (position 0,0,0).

WHAT THE PREFAB CONTAINS (groups under the root)
Floors, Walls, Doors, Beds, Characters (cleaner NPC), Furniture, Ceiling, Lights (bulbs + point lights), Spawn (PlayerSpawn)
Everything has colliders. Hide the "Ceiling" group for a top-down view.

FALLBACK (no script needed)
Models/Hospital_Structure_Combined.obj = the whole structure as ONE model (no ceiling, no lights).
Drag it into the scene, tick "Generate Colliders" in its import settings.
