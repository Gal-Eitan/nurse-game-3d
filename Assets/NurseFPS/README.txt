NURSE FPS  -  first-person nurse prefab with camera

1. Copy the "NurseFPS" folder into your project's Assets folder.
2. Wait for Unity to import. The prefab is built automatically:
      Assets/NurseFPS/Prefabs/NurseFPS.prefab
   If it does not appear: menu  Tools > NurseFPS > Build Nurse FPS Prefab
3. Drag NurseFPS into the scene (stand it on the floor, or put an empty object called "PlayerSpawn"
   in the scene - the nurse starts there automatically; the Hospital3D prefab already has one).
4. DELETE the default "Main Camera" in the scene (the nurse already has her own camera + audio listener).

CONTROLS
WASD / arrows = move   Mouse = look   Shift = sprint   Ctrl or C = crouch
F = flashlight   E = interact   Space = jump (tick "Allow Jump")   Esc = free the mouse

MAKE ANYTHING USABLE
Add the component "NurseInteractable" (+ a Collider) to an object, set the prompt text and hook up "On Interact".

MANUAL SETUP (if the builder fails)
Empty object "NurseFPS" (tag Player) + Character Controller (height 1.7, radius 0.3, center y 0.85) + NurseFPSController.
Child "CameraRoot" at y 1.6, with a child Camera (tag MainCamera, FOV 70, Audio Listener).
Drag CameraRoot and the Camera into the matching slots of NurseFPSController.
