using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > Last Shift > Style Menu &amp; End Screens
/// Restyles the level-select menu and the victory / game over scenes in Assets/Scenes/EndScreens and
/// wires them into the game. Idempotent: existing objects are found by name, restyled and kept
/// (with their wiring); only missing pieces are created. Also:
///  - creates Assets/Data/GameLevels.asset (Tutorial, Easy, Medium, Hard) if missing;
///  - renders Assets/Art/Backgrounds/TutorialHallway.png from the Tutorial level if missing;
///  - puts the menu first in Build Settings, followed by the levels and end screens.
/// Visual language matches the in-game HUD (GameplayHUDBuilder palette, rounded panels).
/// </summary>
public static class MenuScreensStyler
{
    public const string MenuScene = "Assets/Scenes/EndScreens/level_load_screen.unity";
    public const string VictoryScene = "Assets/Scenes/EndScreens/VictoryScreen.unity";
    public const string GameOverScene = "Assets/Scenes/EndScreens/GameOverScreen.unity";
    private const string BackgroundPath = "Assets/Art/Backgrounds/TutorialHallway.png";

    // Palette (mirrors GameplayHUDBuilder / HospitalUIPrefabBuilder).
    private static readonly Color CardBg = new Color(0.07f, 0.07f, 0.07f, 0.94f);
    private static readonly Color RowBg = new Color(0.10f, 0.10f, 0.10f, 1f);
    private static readonly Color TrackBg = new Color(0.02f, 0.02f, 0.02f, 0.9f);
    private static readonly Color ButtonBg = new Color(0.16f, 0.16f, 0.16f, 1f);
    private static readonly Color PrimaryBg = new Color(0.10f, 0.36f, 0.42f, 1f);
    private static readonly Color Teal = new Color(0.36f, 0.80f, 0.85f, 1f);
    private static readonly Color Good = new Color(0.27f, 0.78f, 0.38f, 1f);
    private static readonly Color Bad = new Color(0.92f, 0.22f, 0.22f, 1f);
    private static readonly Color PenaltyColor = new Color(0.86f, 0.22f, 0.22f, 1f);
    private static readonly Color HungerColor = new Color(0.25f, 0.50f, 1.00f, 1f);
    private static readonly Color WakefulnessColor = new Color(1.00f, 0.84f, 0.15f, 1f);
    private static readonly Color Dim = new Color(1f, 1f, 1f, 0.7f);

    [MenuItem("Tools/Last Shift/Style Menu & End Screens")]
    public static void StyleAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        GameLevels levels = EnsureGameLevels();
        Sprite background = EnsureBackground();

        StyleEndScreen(VictoryScene, true, levels, background);
        StyleEndScreen(GameOverScene, false, levels, background);
        StyleMenu(levels, background);
        ConfigureBuildSettings();

        AssetDatabase.SaveAssets();
        Debug.Log("Menu and end screens styled and added to Build Settings.");
    }

    // ================================================================ data + background

    private static GameLevels EnsureGameLevels()
    {
        var levels = AssetDatabase.LoadAssetAtPath<GameLevels>(LevelPropsBuilder.GameLevelsPath);
        if (levels != null)
            return levels;

        levels = ScriptableObject.CreateInstance<GameLevels>();
        AssetDatabase.CreateAsset(levels, LevelPropsBuilder.GameLevelsPath);

        var so = new SerializedObject(levels);
        SerializedProperty list = so.FindProperty("levels");
        (string scene, string title, string desc)[] data =
        {
            ("Tutorial", "Tutorial", "Learn the ropes: read the supply closet, treat your first patient and keep yourself fed and awake."),
            ("Easy", "Easy", "A quiet night. Three patients and plenty of time to find the right treatment."),
            ("Medium", "Medium", "Busier wards and shorter deadlines. Plan your route between rooms."),
            ("Hard", "Hard", "The toughest shift: many patients, little time and no room for mistakes."),
        };
        list.arraySize = data.Length;
        for (int i = 0; i < data.Length; i++)
        {
            SerializedProperty e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("sceneName").stringValue = data[i].scene;
            e.FindPropertyRelative("title").stringValue = data[i].title;
            e.FindPropertyRelative("description").stringValue = data[i].desc;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return levels;
    }

    /// <summary>Renders the Tutorial hallway (existing models) once, as the shared menu backdrop.</summary>
    [MenuItem("Tools/Last Shift/Re-render Menu Backdrop")]
    public static void RerenderBackdrop()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        EnsureBackground(force: true);
        StyleAll();
    }

    private static (GameLevels, Sprite) ReloadAssets() =>
        (AssetDatabase.LoadAssetAtPath<GameLevels>(LevelPropsBuilder.GameLevelsPath),
         AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath));

    private static Sprite EnsureBackground(bool force = false)
    {
        if (force || !File.Exists(BackgroundPath))
        {
            Scene scene = EditorSceneManager.OpenScene(TutorialLevelBuilder.ScenePath, OpenSceneMode.Single);

            // An empty hallway: hide the nurse (arms) and world-space UI (patient bubbles, markers).
            GameObject nurse = GameObject.Find("NurseFPS");
            if (nurse != null) nurse.SetActive(false);
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.renderMode == RenderMode.WorldSpace) c.gameObject.SetActive(false);

            GameObject spawn = GameObject.Find("PlayerSpawn");
            Vector3 eye = (spawn != null ? spawn.transform.position : Vector3.zero) + Vector3.up * 1.6f;

            var camGo = new GameObject("BackdropCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(4f, spawn != null ? spawn.transform.eulerAngles.y : 0f, 0f));
            cam.fieldOfView = 62f;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            Directory.CreateDirectory(Path.GetDirectoryName(BackgroundPath));
            File.WriteAllBytes(BackgroundPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            // The Tutorial is left unsaved; the next OpenScene discards the temporary camera.

            AssetDatabase.ImportAsset(BackgroundPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(BackgroundPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
    }

    // ================================================================ end screens

    private static void StyleEndScreen(string path, bool victory, GameLevels levels, Sprite background)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        (levels, background) = ReloadAssets(); // OpenScene unloads unused assets; old references go stale
        Canvas canvas = FindRoot(scene, "Canvas").GetComponent<Canvas>();
        ConfigureCanvas(canvas);
        Color accent = victory ? Good : Bad;

        Backdrop(canvas, background, victory ? new Color(0.02f, 0.10f, 0.06f, 0.78f) : new Color(0.14f, 0.02f, 0.02f, 0.80f));

        LevelManager manager = Object.FindAnyObjectByType<LevelManager>();
        var lmSo = new SerializedObject(manager);
        lmSo.FindProperty("levels").objectReferenceValue = levels;
        lmSo.FindProperty("mainMenuScene").stringValue = Path.GetFileNameWithoutExtension(MenuScene);
        lmSo.ApplyModifiedPropertiesWithoutUndo();

        RectTransform card = Child(canvas.transform, "ResultsCard");
        Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 800));
        Img(card, CardBg, true);
        RectTransform strip = Child(card, "Accent");
        strip.anchorMin = new Vector2(0, 1); strip.anchorMax = new Vector2(1, 1); strip.pivot = new Vector2(0.5f, 1);
        strip.anchoredPosition = Vector2.zero; strip.sizeDelta = new Vector2(0, 8);
        Img(strip, accent, false);

        // The scene's own title text, restyled and moved into the card.
        RectTransform title = (RectTransform)FindAny(canvas.transform, victory ? "VictoryText" : "GameOverText");
        title.SetParent(card, false);
        Anchor(title, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(720, 90));
        StyleText(title.GetComponent<TMP_Text>(), 68, Color.white, TextAlignmentOptions.Center, true);

        TMP_Text level = Text(card, "LevelText", "", 22, accent, TextAlignmentOptions.Center, true,
            new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(720, 34));
        level.characterSpacing = 6;
        level.fontStyle = FontStyles.Bold | FontStyles.UpperCase;

        TMP_Text reason = Text(card, "ReasonText", "", 27, Dim, TextAlignmentOptions.Center, false,
            new Vector2(0.5f, 1), new Vector2(0, -164), new Vector2(680, 80));
        reason.textWrappingMode = TextWrappingModes.Normal;

        // Results table.
        RectTransform stats = Child(card, "Stats");
        Anchor(stats, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -264), new Vector2(680, 4 * 50));
        TMP_Text treated = StatRow(stats, 0, "Patients treated");
        TMP_Text expired = StatRow(stats, 1, "Requests expired");
        TMP_Text wrong = StatRow(stats, 2, "Wrong treatments");
        TMP_Text time = StatRow(stats, 3, victory ? "Time left on shift" : "Time left on shift");

        // Final resource bars (same colours as the HUD).
        RectTransform bars = Child(card, "FinalBars");
        Anchor(bars, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -490), new Vector2(680, 3 * 42));
        (RectTransform penaltyFill, TMP_Text penaltyValue) = BarRow(bars, 0, "Shift Penalty", PenaltyColor);
        (RectTransform hungerFill, TMP_Text hungerValue) = BarRow(bars, 1, "Hunger", HungerColor);
        (RectTransform wakeFill, TMP_Text wakeValue) = BarRow(bars, 2, "Wakefulness", WakefulnessColor);

        // Buttons: keep the scene's Play Again (re-pointed at this scene's LevelManager), add the rest.
        RectTransform buttons = Child(card, "Buttons");
        Anchor(buttons, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(720, 70));
        var row = GetOrAdd<HorizontalLayoutGroup>(buttons);
        row.spacing = 16;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = false; row.childControlHeight = false;
        row.childForceExpandWidth = false; row.childForceExpandHeight = false;

        Button next = victory ? MakeButton(buttons, "NextLevelButton", "Next Level", true) : null;
        Button again = (Button)FindAny(canvas.transform, "Play Again").GetComponent<Button>();
        again.transform.SetParent(buttons, false);
        StyleButton(again, victory ? "Play Again" : "Try Again", !victory);
        Button menu = MakeButton(buttons, "MainMenuButton", "Main Menu", false);

        Rewire(again, manager.RestartLevel);
        Rewire(menu, manager.LoadMainMenu);
        if (next != null) Rewire(next, manager.NextLevel);
        int order = 0;
        if (next != null) next.transform.SetSiblingIndex(order++);
        again.transform.SetSiblingIndex(order++);
        menu.transform.SetSiblingIndex(order);

        // Results presenter.
        var view = GetOrAdd<ShiftResultsView>(card);
        var vso = new SerializedObject(view);
        SetRefs(vso,
            ("levelText", level), ("reasonText", reason),
            ("treatedValue", treated), ("expiredValue", expired), ("wrongValue", wrong), ("timeValue", time),
            ("penaltyFill", penaltyFill), ("hungerFill", hungerFill), ("wakefulnessFill", wakeFill),
            ("penaltyValue", penaltyValue), ("hungerValue", hungerValue), ("wakefulnessValue", wakeValue),
            ("nextLevelButton", next), ("levelManager", manager));
        vso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static TMP_Text StatRow(RectTransform parent, int index, string label)
    {
        RectTransform row = Child(parent, "Row_" + label.Replace(" ", ""));
        row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
        row.anchoredPosition = new Vector2(0, -index * 50); row.sizeDelta = new Vector2(0, 44);
        Img(row, RowBg, false);
        Text(row, "Label", label, 26, Dim, TextAlignmentOptions.MidlineLeft, false, Vector2.zero, Vector2.zero, Vector2.zero, stretch: (20, 140));
        return Text(row, "Value", "-", 28, Color.white, TextAlignmentOptions.MidlineRight, true, Vector2.zero, Vector2.zero, Vector2.zero, stretch: (420, 20));
    }

    private static (RectTransform fill, TMP_Text value) BarRow(RectTransform parent, int index, string label, Color color)
    {
        RectTransform row = Child(parent, "Bar_" + label.Replace(" ", ""));
        row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0.5f, 1);
        row.anchoredPosition = new Vector2(0, -index * 42); row.sizeDelta = new Vector2(0, 36);

        Text(row, "Label", label, 23, Dim, TextAlignmentOptions.MidlineLeft, false, Vector2.zero, Vector2.zero, Vector2.zero, stretch: (20, 460));

        RectTransform track = Child(row, "Track");
        track.anchorMin = new Vector2(0, 0.5f); track.anchorMax = new Vector2(1, 0.5f);
        track.offsetMin = new Vector2(230, -10); track.offsetMax = new Vector2(-100, 10);
        Img(track, TrackBg, false);

        RectTransform fill = Child(track, "Fill");
        fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.pivot = new Vector2(0, 0.5f);
        fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
        Img(fill, color, false);

        TMP_Text value = Text(row, "Value", "0%", 23, Color.white, TextAlignmentOptions.MidlineRight, true, Vector2.zero, Vector2.zero, Vector2.zero, stretch: (590, 20));
        return (fill, value);
    }

    // ================================================================ menu

    private static void StyleMenu(GameLevels levels, Sprite background)
    {
        Scene scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        (levels, background) = ReloadAssets(); // OpenScene unloads unused assets; old references go stale
        Canvas canvas = FindRoot(scene, "Canvas").GetComponent<Canvas>();
        ConfigureCanvas(canvas);
        var manager = Object.FindAnyObjectByType<MainMenuManager>();

        // The scene's opaque black overlay becomes the tinted shade over the hospital backdrop.
        Transform overlay = FindAny(canvas.transform, "BackgroundOverlay");
        if (overlay != null) overlay.gameObject.SetActive(false);
        Backdrop(canvas, background, new Color(0.01f, 0.06f, 0.08f, 0.74f));

        // Title.
        RectTransform title = (RectTransform)FindAny(canvas.transform, "GameTitle");
        Anchor(title, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1200, 150));
        TMP_Text titleText = title.GetComponent<TMP_Text>();
        StyleText(titleText, 120, Color.white, TextAlignmentOptions.Center, true);
        titleText.text = "LAST SHIFT";
        titleText.characterSpacing = 18;
        Text(canvas.transform, "Tagline", "One night. Every patient counts.", 30, Teal, TextAlignmentOptions.Center, false,
            new Vector2(0.5f, 1), new Vector2(0, -236), new Vector2(1200, 44));

        // Main panel: Start / Settings / Quit.
        RectTransform main = (RectTransform)FindAny(canvas.transform, "MainPanel");
        Anchor(main, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(480, 380));
        Img(main, CardBg, true);
        var vlg = main.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(40, 40, 40, 40);
        vlg.spacing = 22;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true; vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = true;
        StyleButton(FindButton(main, "StartShiftButton"), "Start Shift", true);
        StyleButton(FindButton(main, "SettingsButton"), "Settings", false);
        StyleButton(FindButton(main, "QuitButton"), "Quit", false);

        // Level selection.
        RectTransform select = (RectTransform)FindAny(canvas.transform, "LevelSelectionPanel");
        Anchor(select, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1100, 640));
        Img(select, CardBg, true);

        RectTransform panelTitle = (RectTransform)FindAny(select, "PanelTitle");
        Anchor(panelTitle, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(1000, 60));
        StyleText(panelTitle.GetComponent<TMP_Text>(), 44, Color.white, TextAlignmentOptions.Center, true);
        panelTitle.GetComponent<TMP_Text>().text = "Choose your shift";

        RectTransform grid = (RectTransform)FindAny(select, "LevelGrid");
        Anchor(grid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1040, 130));
        Object.DestroyImmediate(grid.GetComponent<CanvasScaler>()); // scalers only work on root canvases
        var gl = grid.GetComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(240, 120);
        gl.spacing = new Vector2(16, 16);
        gl.childAlignment = TextAnchor.UpperCenter;
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = 4;

        // Four level cards in play order; the existing Tutorial/Medium/Hard buttons are reused, Easy is added.
        var levelButtons = new List<Button>
        {
            FindButton(grid, "Level1Button"),
            FindButton(grid, "LevelButton_Easy") is Button easy && easy != null ? easy : CloneButton(FindButton(grid, "Level1Button"), "LevelButton_Easy"),
            FindButton(grid, "Level2Button"),
            FindButton(grid, "Level3Button"),
        };
        for (int i = 0; i < levelButtons.Count; i++)
        {
            Button b = levelButtons[i];
            b.transform.SetSiblingIndex(i);
            StyleButton(b, levels.Levels[i].title, false, 30);
            SetIntListener(b, manager.SelectLevel, i);
        }

        TMP_Text levelTitle = Text(select, "LevelTitle", "", 40, Teal, TextAlignmentOptions.Left, true,
            new Vector2(0.5f, 1), new Vector2(0, -272), new Vector2(980, 56));
        RectTransform desc = (RectTransform)FindAny(select, "LevelDescription");
        Anchor(desc, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -332), new Vector2(980, 140));
        StyleText(desc.GetComponent<TMP_Text>(), 30, Dim, TextAlignmentOptions.TopLeft, false);
        desc.GetComponent<TMP_Text>().textWrappingMode = TextWrappingModes.Normal;

        Button start = FindButton(select, "StartLevelBUtton");
        Anchor((RectTransform)start.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 36), new Vector2(300, 76));
        StyleButton(start, "Start Shift", true);
        Button back = FindButton(select, "BackButton");
        Anchor((RectTransform)back.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 36), new Vector2(220, 76));
        StyleButton(back, "Back", false);

        // Settings: placeholder content plus the Back button it was missing.
        RectTransform settings = (RectTransform)FindAny(canvas.transform, "SettingsPanel");
        Anchor(settings, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(700, 460));
        Img(settings, CardBg, true);
        Text(settings, "SettingsTitle", "Settings", 44, Color.white, TextAlignmentOptions.Center, true,
            new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(640, 60));
        Text(settings, "SettingsNote", "More options are coming soon.", 28, Dim, TextAlignmentOptions.Center, false,
            new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(640, 80));
        Button settingsBack = MakeButton(settings, "SettingsBackButton", "Back", false);
        Anchor((RectTransform)settingsBack.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(240, 76));
        Rewire(settingsBack, manager.ShowMainMenu);

        var mso = new SerializedObject(manager);
        mso.FindProperty("levels").objectReferenceValue = levels;
        mso.FindProperty("levelTitleText").objectReferenceValue = levelTitle;
        mso.FindProperty("startLevelButton").objectReferenceValue = start;
        SerializedProperty arr = mso.FindProperty("levelButtons");
        arr.arraySize = levelButtons.Count;
        for (int i = 0; i < levelButtons.Count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = levelButtons[i];
        mso.FindProperty("selectedColor").colorValue = PrimaryBg;
        mso.FindProperty("normalColor").colorValue = ButtonBg;
        mso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ================================================================ build settings

    private static void ConfigureBuildSettings()
    {
        // Menu, then every level that exists in GameLevels order (Assets/Scenes/<sceneName>.unity), then end screens.
        var wanted = new List<string> { MenuScene };
        var levels = AssetDatabase.LoadAssetAtPath<GameLevels>(LevelPropsBuilder.GameLevelsPath);
        if (levels != null)
            foreach (GameLevels.Level level in levels.Levels)
            {
                string path = $"Assets/Scenes/{level.sceneName}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    wanted.Add(path);
            }
        wanted.Add(VictoryScene);
        wanted.Add(GameOverScene);
        var scenes = new List<EditorBuildSettingsScene>();
        foreach (string p in wanted)
            scenes.Add(new EditorBuildSettingsScene(p, true));

        // Keep any other scenes already listed (e.g. SampleScene, future levels) after these.
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (!wanted.Contains(s.path))
                scenes.Add(s);

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ================================================================ helpers

    private static void ConfigureCanvas(Canvas canvas)
    {
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = GetOrAdd<CanvasScaler>(canvas);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    /// <summary>Full-screen hospital image + tinted shade, behind everything else on the canvas.</summary>
    private static void Backdrop(Canvas canvas, Sprite sprite, Color shade)
    {
        RectTransform bg = Child(canvas.transform, "Backdrop");
        Stretch(bg);
        var img = GetOrAdd<Image>(bg);
        img.sprite = sprite;
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.color = Color.white;
        img.raycastTarget = false;
        bg.SetSiblingIndex(0);

        RectTransform shadeRt = Child(canvas.transform, "BackdropShade");
        Stretch(shadeRt);
        var shadeImg = GetOrAdd<Image>(shadeRt);
        shadeImg.sprite = null;
        shadeImg.color = shade;
        shadeImg.raycastTarget = false;
        shadeRt.SetSiblingIndex(1);
    }

    private static Button MakeButton(Transform parent, string name, string label, bool primary)
    {
        Transform existing = parent.Find(name);
        if (existing != null && existing.GetComponent<Button>() != null)
        {
            StyleButton(existing.GetComponent<Button>(), label, primary);
            return existing.GetComponent<Button>();
        }

        RectTransform rt = Child(parent, name);
        rt.sizeDelta = new Vector2(220, 70);
        var img = rt.gameObject.AddComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        RectTransform lbl = Child(rt, "Text (TMP)");
        Stretch(lbl);
        lbl.gameObject.AddComponent<TextMeshProUGUI>();
        StyleButton(btn, label, primary);
        return btn;
    }

    private static Button CloneButton(Button source, string name)
    {
        GameObject copy = Object.Instantiate(source.gameObject, source.transform.parent);
        copy.name = name;
        return copy.GetComponent<Button>();
    }

    private static void StyleButton(Button b, string label, bool primary, float fontSize = 30)
    {
        var rt = (RectTransform)b.transform;
        if (rt.sizeDelta.x < 10) rt.sizeDelta = new Vector2(220, 70);
        if (b.transform.parent != null && b.transform.parent.GetComponent<HorizontalLayoutGroup>() != null)
            rt.sizeDelta = new Vector2(220, 70);

        var img = b.targetGraphic is Image tg && tg != null ? tg : GetOrAdd<Image>(b);
        img.sprite = Rounded();
        img.type = Image.Type.Sliced;
        img.color = primary ? PrimaryBg : ButtonBg;
        b.targetGraphic = img;

        // Graphic colour x tint: slightly dim at rest, full on hover, darker when pressed.
        ColorBlock colors = b.colors;
        colors.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        colors.colorMultiplier = 1.3f;
        b.colors = colors;

        TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            StyleText(text, fontSize, Color.white, TextAlignmentOptions.Center, true);
            text.text = label;
        }
    }

    private static void StyleText(TMP_Text t, float size, Color color, TextAlignmentOptions align, bool bold)
    {
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.enableAutoSizing = false;
        t.raycastTarget = false;
    }

    private static TMP_Text Text(Transform parent, string name, string value, float size, Color color,
        TextAlignmentOptions align, bool bold, Vector2 anchor, Vector2 pos, Vector2 sizeDelta,
        (float left, float right)? stretch = null)
    {
        RectTransform rt = Child(parent, name);
        if (stretch.HasValue)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(stretch.Value.left, 0);
            rt.offsetMax = new Vector2(-stretch.Value.right, 0);
        }
        else
        {
            Anchor(rt, anchor, new Vector2(0.5f, 1), pos, sizeDelta);
        }

        var t = GetOrAdd<TextMeshProUGUI>(rt);
        StyleText(t, size, color, align, bold);
        if (string.IsNullOrEmpty(t.text) || !string.IsNullOrEmpty(value))
            t.text = value;
        return t;
    }

    private static void Rewire(Button b, UnityEngine.Events.UnityAction action)
    {
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
        UnityEventTools.AddPersistentListener(b.onClick, action);
        b.onClick.SetPersistentListenerState(0, UnityEngine.Events.UnityEventCallState.RuntimeOnly);
    }

    private static void SetIntListener(Button b, UnityEngine.Events.UnityAction<int> action, int value)
    {
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
        UnityEventTools.AddIntPersistentListener(b.onClick, action, value);
        b.onClick.SetPersistentListenerState(0, UnityEngine.Events.UnityEventCallState.RuntimeOnly);
    }

    private static void SetRefs(SerializedObject so, params (string field, Object value)[] refs)
    {
        foreach ((string field, Object value) in refs)
            so.FindProperty(field).objectReferenceValue = value;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name)
                return root;
        throw new System.InvalidOperationException($"{scene.name}: no root object '{name}'");
    }

    /// <summary>Finds a descendant by name at any depth (objects are moved between parents by this tool).</summary>
    private static Transform FindAny(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    private static Button FindButton(Transform root, string name)
    {
        Transform t = FindAny(root, name);
        return t != null ? t.GetComponent<Button>() : null;
    }

    private static RectTransform Child(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
            return (RectTransform)existing;

        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image Img(RectTransform rt, Color color, bool raycast)
    {
        var img = GetOrAdd<Image>(rt);
        img.enabled = true;
        img.sprite = Rounded();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Get-or-add. Not "GetComponent() ?? AddComponent()": in the editor GetComponent returns a
    /// fake-null object for missing components, which C#'s ?? does not treat as null.
    /// </summary>
    private static T GetOrAdd<T>(Component c) where T : Component
    {
        T existing = c.GetComponent<T>();
        return existing != null ? existing : c.gameObject.AddComponent<T>();
    }

    private static Sprite Rounded() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
}
