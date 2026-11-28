// NurseFPS - builds Assets/NurseFPS/Prefabs/NurseFPS.prefab (first-person nurse + camera).
// Menu: Tools > NurseFPS > Build Nurse FPS Prefab   (also runs once automatically after import)
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NurseFPSTools
{
    public static class NurseFPSBuilder
    {
        const string Root = "Assets/NurseFPS";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string PrefabPath = PrefabDir + "/NurseFPS.prefab";

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.delayCall += AutoBuild;
        }

        static void AutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(PrefabPath)) return;
            if (SessionState.GetBool("NurseFPS.AutoBuilt", false)) return;
            SessionState.SetBool("NurseFPS.AutoBuilt", true);
            Build(false);
        }

        [MenuItem("Tools/NurseFPS/Build Nurse FPS Prefab")]
        static void BuildFromMenu()
        {
            Build(true);
        }

        public static void Build(bool interactive)
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);

            Material sleeve = GetMat("Nurse_Sleeve", new Color(0.97f, 0.97f, 0.98f));
            Material cuff = GetMat("Nurse_Cuff", new Color(0.18f, 0.67f, 0.67f));
            Material skin = GetMat("Nurse_Skin", new Color(0.96f, 0.78f, 0.65f));

            // ---- root: body capsule + controller
            GameObject root = new GameObject("NurseFPS");
            root.tag = "Player";
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.05f;
            NurseFPSController ctrl = root.AddComponent<NurseFPSController>();

            // ---- head + camera
            GameObject head = new GameObject("CameraRoot");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject camGO = new GameObject("PlayerCamera");
            camGO.transform.SetParent(head.transform, false);
            camGO.tag = "MainCamera";
            Camera cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            camGO.AddComponent<AudioListener>();

            // ---- flashlight (off by default, F toggles)
            GameObject fl = new GameObject("Flashlight");
            fl.transform.SetParent(camGO.transform, false);
            fl.transform.localPosition = new Vector3(0.1f, -0.1f, 0.15f);
            Light light = fl.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 12f;
            light.spotAngle = 55f;
            light.intensity = 1.6f;
            light.color = new Color(1f, 0.95f, 0.8f);
            light.shadows = LightShadows.None;
            light.enabled = false;

            // ---- first-person arms
            GameObject arms = new GameObject("Arms");
            arms.transform.SetParent(camGO.transform, false);
            MakeArm(arms.transform, "Arm_R", 1f, sleeve, cuff, skin);
            MakeArm(arms.transform, "Arm_L", -1f, sleeve, cuff, skin);

            ctrl.cameraRoot = head.transform;
            ctrl.playerCamera = cam;
            ctrl.flashlight = light;
            ctrl.arms = arms.transform;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("NurseFPS: prefab created at " + PrefabPath);
            if (interactive && prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        static void MakeArm(Transform parent, string name, float side, Material sleeve, Material cuff, Material skin)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(0.26f * side, -0.34f, 0.18f);
            pivot.transform.localRotation = Quaternion.Euler(-12f, -10f * side, 0f);
            Part(pivot.transform, "Sleeve", new Vector3(0f, 0f, 0.17f), new Vector3(0.11f, 0.11f, 0.34f), sleeve);
            Part(pivot.transform, "Cuff", new Vector3(0f, 0f, 0.355f), new Vector3(0.118f, 0.118f, 0.035f), cuff);
            Part(pivot.transform, "Hand", new Vector3(0f, -0.005f, 0.44f), new Vector3(0.09f, 0.05f, 0.13f), skin);
            Part(pivot.transform, "Thumb", new Vector3(-0.05f * side, 0f, 0.42f), new Vector3(0.03f, 0.03f, 0.07f), skin);
        }

        static void Part(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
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

        static Material GetMat(string name, Color c)
        {
            string path = MatDir + "/M_" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(LitShader());
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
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
