using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > Last Shift > Build Gameplay HUD
/// Builds Assets/UI/HUD/ResourceBar.prefab and Assets/UI/HUD/GameplayHUD.prefab.
/// Palette and construction follow HospitalUIPrefabBuilder so all UI shares one look.
/// The HUD finds PlayerStats / ShiftTimer in whatever scene it is dropped into.
/// </summary>
public static class GameplayHUDBuilder
{
    private const string Folder = "Assets/UI/HUD";

    // Shared with HospitalUIPrefabBuilder's palette, slightly more transparent so the HUD obstructs less.
    private static readonly Color PanelBg = new Color(0.07f, 0.07f, 0.07f, 0.72f);
    private static readonly Color HeaderBg = new Color(0.02f, 0.02f, 0.02f, 1f); // = HospitalUIPrefabBuilder.HeaderBg
    private static readonly Color RowBg = new Color(0.10f, 0.10f, 0.10f, 1f);    // = HospitalUIPrefabBuilder.RowBg
    private static readonly Color TrackBg = new Color(0.02f, 0.02f, 0.02f, 0.9f);
    private static readonly Color ButtonBg = new Color(0.12f, 0.12f, 0.12f, 1f);    // = HospitalUIPrefabBuilder.ButtonBg
    private static readonly Color TakeBg = new Color(0.10f, 0.26f, 0.30f, 1f);      // = HospitalUIPrefabBuilder.TakeBg
    private static readonly Color PillColor = new Color(0.5f, 0.78f, 1f, 1f);       // = HospitalUIPrefabBuilder.PillColor
    private static readonly Color OutlineIdle = new Color(1f, 1f, 1f, 0.15f);
    private static readonly Color Danger = new Color(1f, 0.32f, 0.25f, 1f);

    // Bar colours carried over from the 2D HUD (red / blue / yellow), lightened for readability.
    private static readonly Color PenaltyColor = new Color(0.86f, 0.22f, 0.22f, 1f);
    private static readonly Color HungerColor = new Color(0.25f, 0.50f, 1.00f, 1f);
    private static readonly Color WakefulnessColor = new Color(1.00f, 0.84f, 0.15f, 1f);

    // Left column (top-left, 1920x1080 reference): shift timer, resource bars, then the tutorial panel.
    // Its right edge (24 + 560) stays left of the centred container panel (starts at x = 610).
    private const float LeftX = 24f;
    private const float LeftColumnWidth = 544f;
    private const float TimerTop = 24f;
    private const float TimerHeight = 118f;
    private const float BarRowWidth = 520f;
    private const float BarRowHeight = 50f;
    private const float BarsPad = 12f, BarsSpacing = 6f;
    private const float BarsTop = TimerTop + TimerHeight + 12f;                                   // 154
    private const float BarsHeight = BarsPad * 2 + BarRowHeight * 3 + BarsSpacing * 2;           // 186
    private const float TutorialTop = BarsTop + BarsHeight + 16f;                                // 356

    [MenuItem("Tools/Last Shift/Build Gameplay HUD")]
    public static void Build()
    {
        EnsureFolder();

        GameObject barPrefab = SaveRoot(BuildResourceBar(), "ResourceBar");
        GameObject monitorRowPrefab = SaveRoot(BuildMonitorRow(), "PatientMonitorRow");
        GameObject itemEntryPrefab = SaveRoot(BuildMedicalItemEntry(), "MedicalItemEntry");
        SaveRoot(BuildHUD(barPrefab, monitorRowPrefab, itemEntryPrefab), "GameplayHUD");

        // These two have scene instances with per-instance wiring (Tutorial's Continue button,
        // bubbles under beds). Recreating them would drop those overrides, so when they already
        // exist only their layout is re-applied IN PLACE (object IDs and wiring are kept).
        BuildOrUpdateLayout("PatientBubble", BuildPatientBubble, LayoutPatientBubble);
        BuildOrUpdateLayout("TutorialUI", BuildTutorialUI, LayoutTutorialUI);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Gameplay HUD prefabs created in " + Folder);
    }

    [MenuItem("Tools/Last Shift/Rebuild Scene-Wired Prefabs (resets Tutorial wiring)")]
    public static void RebuildSceneWiredPrefabs()
    {
        EnsureFolder();
        SaveRoot(BuildPatientBubble(), "PatientBubble");
        SaveRoot(BuildTutorialUI(), "TutorialUI");
        AssetDatabase.SaveAssets();
        Debug.LogWarning("PatientBubble and TutorialUI rebuilt. Rebuild the Tutorial level (or re-wire its Continue button) to restore scene wiring.");
    }

    /// <summary>Builds the prefab if missing; otherwise edits the existing prefab's layout in place.</summary>
    private static void BuildOrUpdateLayout(string name, System.Func<GameObject> build, System.Action<GameObject> layout)
    {
        string path = Folder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            SaveRoot(build(), name);
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            layout(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path); // same asset: existing object IDs are preserved
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static RectTransform R(GameObject root, string path) => (RectTransform)root.transform.Find(path);

    private static TMP_Text T(GameObject root, string path) => root.transform.Find(path).GetComponent<TMP_Text>();

    // ---------------------------------------------------------------- HUD

    private static GameObject BuildHUD(GameObject barPrefab, GameObject monitorRowPrefab, GameObject itemEntryPrefab)
    {
        var root = new GameObject("GameplayHUD", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        BuildResourcePanel((RectTransform)root.transform, barPrefab);
        BuildShiftTimer((RectTransform)root.transform);
        BuildFeedbackMessage((RectTransform)root.transform);
        BuildPatientMonitor((RectTransform)root.transform, monitorRowPrefab);
        BuildHeldItemView((RectTransform)root.transform);
        BuildContainerPanel((RectTransform)root.transform, itemEntryPrefab); // last = drawn on top

        // Both lay themselves out at runtime (inspection panel) or draw with OnGUI (confirmation).
        root.AddComponent<PatientInspectionPanel>();
        root.AddComponent<TreatmentConfirmationOnGUI>();
        return root;
    }

    // ---------------------------------------------------------------- held item + medical container

    private static void BuildHeldItemView(RectTransform parent)
    {
        RectTransform slot = NewRect("HeldItem", parent);
        Anchor(slot, new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(380, 88));
        Img(slot, PanelBg, false, Rounded());
        var view = slot.gameObject.AddComponent<HeldItemView>();

        RectTransform caption = NewRect("Caption", slot);
        caption.anchorMin = new Vector2(0, 1);
        caption.anchorMax = new Vector2(1, 1);
        caption.pivot = new Vector2(0, 1);
        caption.offsetMin = new Vector2(96, -32);
        caption.offsetMax = new Vector2(-14, -8);
        TextMeshProUGUI captionText = Txt(caption, "HOLDING", 18, TextAlignmentOptions.TopLeft);
        captionText.color = new Color(1, 1, 1, 0.6f);
        captionText.characterSpacing = 4;

        RectTransform icon = NewRect("Icon", slot);
        Anchor(icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(60, 60));
        Image iconImg = Img(icon, Color.white, false, null);
        iconImg.preserveAspect = true;

        RectTransform label = NewRect("Label", slot);
        label.anchorMin = new Vector2(0, 0);
        label.anchorMax = new Vector2(1, 1);
        label.offsetMin = new Vector2(96, 8);
        label.offsetMax = new Vector2(-14, -32);
        TextMeshProUGUI labelText = Txt(label, "Hands free", 28, TextAlignmentOptions.MidlineLeft);
        labelText.fontStyle = FontStyles.Bold;

        SetRef(view, "icon", iconImg);
        SetRef(view, "label", labelText);
    }

    private static void BuildContainerPanel(RectTransform parent, GameObject entryPrefab)
    {
        RectTransform holder = NewRect("MedicalContainer", parent);
        Stretch(holder, 0, 0, 0, 0);
        var ui = holder.gameObject.AddComponent<MedicalContainerUI>();

        RectTransform panel = NewRect("Panel", holder);
        Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(700, 760)); // clears the Patient Monitor window when both are open
        // Fully opaque: world-space patient bubbles behind a modal panel must not show through.
        Img(panel, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f), true, Rounded());

        RectTransform header = NewRect("Header", panel);
        header.anchorMin = new Vector2(0, 1);
        header.anchorMax = new Vector2(1, 1);
        header.pivot = new Vector2(0.5f, 1);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0, 74);
        Img(header, HeaderBg, false, Rounded());

        RectTransform title = NewRect("Title", header);
        Stretch(title, 22, 200, 0, 0);
        TextMeshProUGUI titleText = Txt(title, "Medical Supplies", 32, TextAlignmentOptions.MidlineLeft);
        titleText.fontStyle = FontStyles.Bold;

        Button close = MakeButton(header, "CloseButton", "Close  [E]", 24, ButtonBg,
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(176, 52));

        RectTransform hintRt = NewRect("Hint", panel);
        hintRt.anchorMin = new Vector2(0, 1);
        hintRt.anchorMax = new Vector2(1, 1);
        hintRt.pivot = new Vector2(0.5f, 1);
        hintRt.offsetMin = new Vector2(20, -118);
        hintRt.offsetMax = new Vector2(-20, -80);
        TextMeshProUGUI hint = Txt(hintRt, "Take what treats your patient  ·  Scroll: wheel or Up / Down", 21, TextAlignmentOptions.MidlineLeft);
        hint.color = new Color(1, 1, 1, 0.65f);

        ScrollRect scroll = BuildScrollList(panel, 12, 12, 124, 146, out RectTransform content);
        scroll.GetComponentInChildren<VerticalLayoutGroup>().spacing = 10;

        // Footer: message line + holding / put back.
        RectTransform message = NewRect("Message", panel);
        message.anchorMin = new Vector2(0, 0);
        message.anchorMax = new Vector2(1, 0);
        message.pivot = new Vector2(0.5f, 0);
        message.offsetMin = new Vector2(20, 88);
        message.offsetMax = new Vector2(-20, 134);
        TextMeshProUGUI messageText = Txt(message, "", 24, TextAlignmentOptions.MidlineLeft);
        messageText.color = new Color(1.00f, 0.62f, 0.15f, 1f);
        message.gameObject.SetActive(false);

        RectTransform holding = NewRect("Holding", panel);
        holding.anchorMin = new Vector2(0, 0);
        holding.anchorMax = new Vector2(1, 0);
        holding.pivot = new Vector2(0.5f, 0);
        holding.offsetMin = new Vector2(20, 18);
        holding.offsetMax = new Vector2(-222, 76);
        TextMeshProUGUI holdingText = Txt(holding, "Hands free", 27, TextAlignmentOptions.MidlineLeft);

        Button putBack = MakeButton(panel, "PutBackButton", "Put back", 24, ButtonBg,
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 18), new Vector2(190, 58));
        putBack.gameObject.SetActive(false);

        SetRef(ui, "menuPanel", panel.gameObject);
        SetRef(ui, "itemListContent", content);
        SetRef(ui, "itemButtonPrefab", entryPrefab.GetComponent<MedicalItemButton>());
        SetRef(ui, "titleText", titleText);
        SetRef(ui, "holdingText", holdingText);
        SetRef(ui, "putBackButton", putBack);
        SetRef(ui, "closeButton", close);
        SetRef(ui, "messageText", messageText);
        SetRef(ui, "scrollRect", scroll);

        // Default scroll keys/wheel, serialized so they can be rebound in the Inspector.
        System.Func<string, InputAction> action = field => (InputAction)typeof(MedicalContainerUI)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(ui);
        MedicalContainerUI.AddDefaultScrollBindings(action("wheelAction"), action("scrollUpAction"), action("scrollDownAction"));

        // Default close keys, serialized so they can be rebound in the Inspector.
        var closeAction = (UnityEngine.InputSystem.InputAction)typeof(MedicalContainerUI)
            .GetField("closeAction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(ui);
        if (closeAction.bindings.Count == 0)
        {
            closeAction.AddBinding("<Keyboard>/e");
            closeAction.AddBinding("<Keyboard>/escape");
        }

        panel.gameObject.SetActive(false);
    }

    private static GameObject BuildMedicalItemEntry()
    {
        RectTransform root = NewRect("MedicalItemEntry", null);
        root.sizeDelta = new Vector2(680, 156);
        Img(root, RowBg, true, Rounded());
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 156;
        var entry = root.gameObject.AddComponent<MedicalItemButton>();

        RectTransform iconBg = NewRect("IconFrame", root);
        Anchor(iconBg, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(100, 100));
        Img(iconBg, TrackBg, false, Rounded());
        RectTransform icon = NewRect("Icon", iconBg);
        Stretch(icon, 10, 10, 10, 10);
        Image iconImg = Img(icon, Color.white, false, null);
        iconImg.preserveAspect = true;

        RectTransform name = NewRect("Name", root);
        name.anchorMin = new Vector2(0, 1);
        name.anchorMax = new Vector2(1, 1);
        name.pivot = new Vector2(0, 1);
        name.offsetMin = new Vector2(132, -50);
        name.offsetMax = new Vector2(-160, -12);
        TextMeshProUGUI nameText = Txt(name, "Item", 30, TextAlignmentOptions.TopLeft);
        nameText.fontStyle = FontStyles.Bold;

        RectTransform desc = NewRect("Description", root);
        desc.anchorMin = new Vector2(0, 0);
        desc.anchorMax = new Vector2(1, 1);
        desc.offsetMin = new Vector2(132, 46);
        desc.offsetMax = new Vector2(-160, -52);
        TextMeshProUGUI descText = Txt(desc, "Description", 21, TextAlignmentOptions.TopLeft);
        descText.textWrappingMode = TextWrappingModes.Normal;
        descText.color = new Color(1, 1, 1, 0.8f);
        // Long descriptions shrink to fit (the panel can't get wider without hitting the monitor).
        descText.enableAutoSizing = true;
        descText.fontSizeMin = 16;
        descText.fontSizeMax = 21;

        RectTransform treats = NewRect("Treats", root);
        treats.anchorMin = new Vector2(0, 0);
        treats.anchorMax = new Vector2(1, 0);
        treats.pivot = new Vector2(0, 0);
        treats.offsetMin = new Vector2(132, 12);
        treats.offsetMax = new Vector2(-160, 44);
        TextMeshProUGUI treatsText = Txt(treats, "Treats: ", 24, TextAlignmentOptions.BottomLeft);
        treatsText.fontStyle = FontStyles.Bold;
        treatsText.color = PillColor;
        treatsText.enableAutoSizing = true; // items treating several symptoms stay on one line
        treatsText.fontSizeMin = 18;
        treatsText.fontSizeMax = 24;

        Button take = MakeButton(root, "TakeButton", "Take", 27, TakeBg,
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(132, 58));

        SetRef(entry, "itemIcon", iconImg);
        SetRef(entry, "itemName", nameText);
        SetRef(entry, "itemDescription", descText);
        SetRef(entry, "treatsText", treatsText);
        SetRef(entry, "selectButton", take);
        return root.gameObject;
    }

    private static Button MakeButton(Transform parent, string name, string label, float fontSize, Color bg,
        Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform rt = NewRect(name, parent);
        Anchor(rt, anchor, pivot, pos, size);
        Image img = Img(rt, bg, true, Rounded());
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        RectTransform lbl = NewRect("Label", rt);
        Stretch(lbl, 4, 4, 0, 0);
        Txt(lbl, label, fontSize, TextAlignmentOptions.Center);
        return btn;
    }

    // ---------------------------------------------------------------- patient monitor

    private static void BuildPatientMonitor(RectTransform parent, GameObject rowPrefab)
    {
        RectTransform holder = NewRect("PatientMonitor", parent);
        Stretch(holder, 0, 0, 0, 0);
        var panel = holder.gameObject.AddComponent<PatientMonitorPanel>();

        // Persistent key hint (top-right).
        RectTransform hint = NewRect("Hint", holder);
        Anchor(hint, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(440, 56));
        Img(hint, PanelBg, false, Rounded());
        RectTransform hintTextRt = NewRect("HintText", hint);
        Stretch(hintTextRt, 12, 12, 0, 0);
        TextMeshProUGUI hintText = Txt(hintTextRt, "[R]  Patient Monitor  (0)", 25, TextAlignmentOptions.Center);

        // Window (right side, below the hint). Not a raycast blocker: gameplay keeps the mouse.
        RectTransform window = NewRect("Window", holder);
        Anchor(window, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, -20), new Vector2(580, 640));
        Img(window, PanelBg, false, Rounded());

        RectTransform header = NewRect("Header", window);
        header.anchorMin = new Vector2(0, 1);
        header.anchorMax = new Vector2(1, 1);
        header.pivot = new Vector2(0.5f, 1);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0, 66);
        Img(header, HeaderBg, false, Rounded());

        RectTransform title = NewRect("Title", header);
        Stretch(title, 18, 180, 0, 0);
        TextMeshProUGUI titleText = Txt(title, "PATIENT MONITOR", 27, TextAlignmentOptions.MidlineLeft);
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 4;

        RectTransform count = NewRect("Count", header);
        count.anchorMin = new Vector2(1, 0);
        count.anchorMax = new Vector2(1, 1);
        count.pivot = new Vector2(1, 0.5f);
        count.anchoredPosition = new Vector2(-18, 0);
        count.sizeDelta = new Vector2(170, 0);
        TextMeshProUGUI countText = Txt(count, "0 patients", 25, TextAlignmentOptions.MidlineRight);
        countText.color = new Color(1, 1, 1, 0.7f);

        ScrollRect scroll = BuildScrollList(window, 10, 10, 76, 10, out RectTransform content);

        RectTransform empty = NewRect("EmptyState", window);
        Stretch(empty, 30, 30, 76, 10);
        TextMeshProUGUI emptyText = Txt(empty, "No patients need attention right now.", 27, TextAlignmentOptions.Center);
        emptyText.color = new Color(1, 1, 1, 0.6f);
        emptyText.textWrappingMode = TextWrappingModes.Normal;

        SetRef(panel, "window", window.gameObject);
        SetRef(panel, "content", content);
        SetRef(panel, "scrollRect", scroll);
        SetRef(panel, "rowPrefab", rowPrefab.GetComponent<PatientMonitorRow>());
        SetRef(panel, "emptyState", empty.gameObject);
        SetRef(panel, "countText", countText);
        SetRef(panel, "hintText", hintText);
        window.gameObject.SetActive(false);
    }

    private static GameObject BuildMonitorRow()
    {
        RectTransform root = NewRect("PatientMonitorRow", null);
        root.sizeDelta = new Vector2(540, 94);
        Img(root, RowBg, false, Rounded());
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 94;
        var row = root.gameObject.AddComponent<PatientMonitorRow>();

        RectTransform strip = NewRect("UrgencyStrip", root);
        strip.anchorMin = new Vector2(0, 0);
        strip.anchorMax = new Vector2(0, 1);
        strip.pivot = new Vector2(0, 0.5f);
        strip.offsetMin = new Vector2(0, 0);
        strip.offsetMax = new Vector2(8, 0);
        Image stripImg = Img(strip, Color.green, false, Rounded());

        // Left column: name + room on top, symptom below.
        RectTransform name = NewRect("NameText", root);
        name.anchorMin = new Vector2(0, 0.5f);
        name.anchorMax = new Vector2(1, 1);
        name.offsetMin = new Vector2(22, 0);
        name.offsetMax = new Vector2(-300, -8);
        TextMeshProUGUI nameText = Txt(name, "Patient", 27, TextAlignmentOptions.BottomLeft);
        nameText.fontStyle = FontStyles.Bold;

        RectTransform room = NewRect("RoomText", root);
        room.anchorMin = new Vector2(1, 0.5f);
        room.anchorMax = new Vector2(1, 1);
        room.pivot = new Vector2(1, 0.5f);
        room.offsetMin = new Vector2(-296, 0);
        room.offsetMax = new Vector2(-170, -8);
        TextMeshProUGUI roomText = Txt(room, "Room", 22, TextAlignmentOptions.BottomLeft);
        roomText.color = new Color(1, 1, 1, 0.6f);

        RectTransform symptom = NewRect("SymptomText", root);
        symptom.anchorMin = new Vector2(0, 0);
        symptom.anchorMax = new Vector2(1, 0.5f);
        symptom.offsetMin = new Vector2(22, 8);
        symptom.offsetMax = new Vector2(-170, 0);
        TextMeshProUGUI symptomText = Txt(symptom, "Symptom", 26, TextAlignmentOptions.TopLeft);
        symptomText.color = new Color(0.82f, 0.92f, 1f, 1f);

        // Right column: urgency label on top, remaining-time bar + time below.
        RectTransform urgency = NewRect("UrgencyText", root);
        urgency.anchorMin = new Vector2(1, 0.5f);
        urgency.anchorMax = new Vector2(1, 1);
        urgency.pivot = new Vector2(1, 0.5f);
        urgency.offsetMin = new Vector2(-160, 0);
        urgency.offsetMax = new Vector2(-14, -8);
        TextMeshProUGUI urgencyText = Txt(urgency, "Stable", 25, TextAlignmentOptions.BottomRight);
        urgencyText.fontStyle = FontStyles.Bold;

        // Bar + time label share the right column; the label is wide enough for "No limit".
        RectTransform track = NewRect("TimeTrack", root);
        Anchor(track, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-114, -20), new Vector2(56, 12));
        Img(track, TrackBg, false, Rounded());

        RectTransform fill = NewRect("TimeFill", track);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.pivot = new Vector2(0, 0.5f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image fillImg = Img(fill, Color.green, false, Rounded());

        RectTransform time = NewRect("TimeText", root);
        Anchor(time, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, -20), new Vector2(98, 30));
        TextMeshProUGUI timeText = Txt(time, "0:00", 22, TextAlignmentOptions.MidlineRight);

        SetRef(row, "nameText", nameText);
        SetRef(row, "roomText", roomText);
        SetRef(row, "symptomText", symptomText);
        SetRef(row, "urgencyText", urgencyText);
        SetRef(row, "urgencyStrip", stripImg);
        SetRef(row, "timeFill", fill);
        SetRef(row, "timeFillImage", fillImg);
        SetRef(row, "timeText", timeText);
        return root.gameObject;
    }

    /// <summary>ScrollView -> Viewport(RectMask2D) -> Content(VLG + ContentSizeFitter) + vertical Scrollbar.</summary>
    private static ScrollRect BuildScrollList(RectTransform parent, float l, float r, float t, float b, out RectTransform content)
    {
        RectTransform sv = NewRect("ScrollView", parent);
        Stretch(sv, l, r, t, b);
        var scroll = sv.gameObject.AddComponent<ScrollRect>();

        RectTransform viewport = NewRect("Viewport", sv);
        Stretch(viewport, 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        // Transparent graphic so the ScrollRect can receive wheel/drag when the cursor is free.
        Img(viewport, new Color(0, 0, 0, 0), true, null);

        content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(4, 12, 4, 4);
        vlg.spacing = 8;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform sbRt = NewRect("Scrollbar", sv);
        sbRt.anchorMin = new Vector2(1, 0);
        sbRt.anchorMax = new Vector2(1, 1);
        sbRt.pivot = new Vector2(1, 1);
        sbRt.anchoredPosition = Vector2.zero;
        sbRt.sizeDelta = new Vector2(6, 0);
        Img(sbRt, new Color(1, 1, 1, 0.05f), false, Rounded());
        var sb = sbRt.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        RectTransform handle = NewRect("Handle", sbRt);
        Stretch(handle, 0, 0, 0, 0);
        Image handleImg = Img(handle, new Color(0.75f, 0.75f, 0.75f, 0.8f), false, Rounded());
        sb.handleRect = handle;
        sb.targetGraphic = handleImg;

        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 25;
        scroll.verticalScrollbar = sb;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        return scroll;
    }

    private static void BuildFeedbackMessage(RectTransform parent)
    {
        RectTransform holder = NewRect("PatientFeedback", parent);
        Stretch(holder, 0, 0, 0, 0);
        var view = holder.gameObject.AddComponent<PatientFeedbackView>();

        // Lower-centre, clear of the crosshair and the [E] prompt. Its top (64 + 70 = 134 px up) stays
        // below the container panel (bottom 150) and the Patient Monitor window (bottom 200), so
        // messages that arrive while a menu is open are never hidden behind it.
        RectTransform panel = NewRect("Panel", holder);
        Anchor(panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 64), new Vector2(700, 70));
        Img(panel, PanelBg, false, Rounded());

        RectTransform accent = NewRect("Accent", panel);
        accent.anchorMin = new Vector2(0, 0);
        accent.anchorMax = new Vector2(0, 1);
        accent.pivot = new Vector2(0, 0.5f);
        accent.offsetMin = new Vector2(0, 0);
        accent.offsetMax = new Vector2(8, 0);
        Image accentImg = Img(accent, Color.white, false, Rounded());

        RectTransform text = NewRect("Message", panel);
        Stretch(text, 24, 16, 0, 0);
        TextMeshProUGUI messageText = Txt(text, "", 30, TextAlignmentOptions.Center);

        SetRef(view, "panel", panel.gameObject);
        SetRef(view, "messageText", messageText);
        SetRef(view, "accent", accentImg);
        panel.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- tutorial message panel

    /// <summary>
    /// Separate canvas (only the Tutorial level needs it). Top-left under the resource bars: the only
    /// spot that never overlaps the container panel (centre), Patient Monitor (right) or timer.
    /// </summary>
    private static GameObject BuildTutorialUI()
    {
        var root = new GameObject("TutorialUI", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        var ui = root.AddComponent<TutorialUI>();

        RectTransform panel = NewRect("Panel", (RectTransform)root.transform);
        Anchor(panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -216), new Vector2(520, 250));
        Img(panel, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.92f), true, Rounded());

        RectTransform accent = NewRect("Accent", panel);
        accent.anchorMin = new Vector2(0, 0);
        accent.anchorMax = new Vector2(0, 1);
        accent.pivot = new Vector2(0, 0.5f);
        accent.offsetMin = Vector2.zero;
        accent.offsetMax = new Vector2(8, 0);
        Img(accent, new Color(1.00f, 0.84f, 0.15f, 1f), false, Rounded());

        RectTransform caption = NewRect("Caption", panel);
        caption.anchorMin = new Vector2(0, 1);
        caption.anchorMax = new Vector2(1, 1);
        caption.offsetMin = new Vector2(26, -34);
        caption.offsetMax = new Vector2(-18, -10);
        TextMeshProUGUI captionText = Txt(caption, "TUTORIAL", 15, TextAlignmentOptions.TopLeft);
        captionText.color = new Color(1.00f, 0.84f, 0.15f, 1f);
        captionText.characterSpacing = 4;

        RectTransform title = NewRect("Title", panel);
        title.anchorMin = new Vector2(0, 1);
        title.anchorMax = new Vector2(1, 1);
        title.offsetMin = new Vector2(26, -72);
        title.offsetMax = new Vector2(-18, -34);
        TextMeshProUGUI titleText = Txt(title, "Title", 28, TextAlignmentOptions.TopLeft);
        titleText.fontStyle = FontStyles.Bold;

        RectTransform body = NewRect("Description", panel);
        body.anchorMin = new Vector2(0, 0);
        body.anchorMax = new Vector2(1, 1);
        body.offsetMin = new Vector2(26, 66);
        body.offsetMax = new Vector2(-18, -78);
        TextMeshProUGUI bodyText = Txt(body, "Description", 21, TextAlignmentOptions.TopLeft);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.color = new Color(1, 1, 1, 0.85f);

        Button cont = MakeButton(panel, "ContinueButton", "Continue  [Enter]", 20, TakeBg,
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 14), new Vector2(220, 44));

        SetRef(ui, "panel", panel.gameObject);
        SetRef(ui, "titleText", titleText);
        SetRef(ui, "descriptionText", bodyText);
        SetRef(ui, "continueButton", cont.gameObject);

        var continueAction = (InputAction)typeof(TutorialUI)
            .GetField("continueAction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(ui);
        if (continueAction.bindings.Count == 0)
        {
            continueAction.AddBinding("<Keyboard>/enter");
            continueAction.AddBinding("<Keyboard>/numpadEnter");
        }

        LayoutTutorialUI(root);
        panel.gameObject.SetActive(false);
        return root;
    }

    /// <summary>
    /// Geometry and font sizes only (no new objects or references), so it can be re-applied in place
    /// to the existing prefab without breaking the Tutorial scene's wiring. Left column, under the bars.
    /// </summary>
    private static void LayoutTutorialUI(GameObject root)
    {
        Anchor(R(root, "Panel"), new Vector2(0, 1), new Vector2(0, 1), new Vector2(LeftX, -TutorialTop), new Vector2(560, 300));

        RectTransform caption = R(root, "Panel/Caption");
        caption.offsetMin = new Vector2(26, -40);
        caption.offsetMax = new Vector2(-18, -10);
        T(root, "Panel/Caption").fontSize = 19;

        RectTransform title = R(root, "Panel/Title");
        title.offsetMin = new Vector2(26, -88);
        title.offsetMax = new Vector2(-18, -42);
        T(root, "Panel/Title").fontSize = 35;

        RectTransform body = R(root, "Panel/Description");
        body.offsetMin = new Vector2(26, 80);
        body.offsetMax = new Vector2(-18, -94);
        T(root, "Panel/Description").fontSize = 26;

        Anchor(R(root, "Panel/ContinueButton"), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 14), new Vector2(264, 54));
        T(root, "Panel/ContinueButton/Label").fontSize = 25;
    }

    // ---------------------------------------------------------------- patient bubble (world space)

    private static GameObject BuildPatientBubble()
    {
        var root = new GameObject("PatientBubble", typeof(RectTransform));
        var rootRt = (RectTransform)root.transform;
        rootRt.sizeDelta = new Vector2(380, 120);
        rootRt.pivot = new Vector2(0.5f, 0f);
        rootRt.localScale = Vector3.one * 0.004f; // 380 px -> ~1.5 m wide

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var bubble = root.AddComponent<ItemBubble>();

        RectTransform visual = NewRect("Visual", rootRt);
        Stretch(visual, 0, 0, 0, 0);

        // tail pointing down at the patient
        RectTransform tail = NewRect("Tail", visual);
        Anchor(tail, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(26, 26));
        tail.localRotation = Quaternion.Euler(0, 0, 45);
        Img(tail, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.9f), false, null);

        RectTransform panel = NewRect("Panel", visual);
        Stretch(panel, 0, 0, 0, 10);
        Img(panel, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.9f), false, Rounded());

        RectTransform marker = NewRect("UrgencyMarker", panel);
        Anchor(marker, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(30, 30));
        Image markerImg = Img(marker, Color.green, false, Knob());

        RectTransform icon = NewRect("SymptomIcon", panel);
        Anchor(icon, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(64, 64));
        Image iconImg = Img(icon, Color.white, false, null);
        iconImg.preserveAspect = true;
        icon.gameObject.SetActive(false);

        RectTransform symptom = NewRect("SymptomText", panel);
        symptom.anchorMin = new Vector2(0, 0.45f);
        symptom.anchorMax = new Vector2(1, 1);
        symptom.offsetMin = new Vector2(64, 0);
        symptom.offsetMax = new Vector2(-16, -8);
        TextMeshProUGUI symptomText = Txt(symptom, "Symptom", 40, TextAlignmentOptions.BottomLeft);
        symptomText.fontStyle = FontStyles.Bold;
        // Long symptom names shrink to fit instead of clipping.
        symptomText.enableAutoSizing = true;
        symptomText.fontSizeMin = 26;
        symptomText.fontSizeMax = 40;

        RectTransform urgency = NewRect("UrgencyText", panel);
        urgency.anchorMin = new Vector2(0, 0);
        urgency.anchorMax = new Vector2(1, 0.45f);
        urgency.offsetMin = new Vector2(64, 8);
        urgency.offsetMax = new Vector2(-16, 0);
        TextMeshProUGUI urgencyText = Txt(urgency, "Stable", 32, TextAlignmentOptions.TopLeft);
        urgencyText.fontStyle = FontStyles.Bold;

        SetRef(bubble, "visualRoot", visual.gameObject);
        SetRef(bubble, "symptomText", symptomText);
        SetRef(bubble, "urgencyText", urgencyText);
        SetRef(bubble, "urgencyMarker", markerImg);
        SetRef(bubble, "symptomIcon", iconImg);
        LayoutPatientBubble(root);
        return root;
    }

    /// <summary>Geometry and font sizes only; safe to re-apply in place (see LayoutTutorialUI).</summary>
    private static void LayoutPatientBubble(GameObject root)
    {
        var rootRt = (RectTransform)root.transform;
        rootRt.sizeDelta = new Vector2(460, 140);
        rootRt.localScale = Vector3.one * 0.004f; // 460 px -> ~1.8 m wide

        Anchor(R(root, "Visual/Tail"), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(30, 30));
        Anchor(R(root, "Visual/Panel/UrgencyMarker"), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(36, 36));
        Anchor(R(root, "Visual/Panel/SymptomIcon"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(76, 76));

        R(root, "Visual/Panel/SymptomText").offsetMin = new Vector2(74, 0);
        var symptom = T(root, "Visual/Panel/SymptomText");
        symptom.fontSize = 50;
        symptom.fontSizeMax = 50;
        symptom.fontSizeMin = 32;

        RectTransform urgency = R(root, "Visual/Panel/UrgencyText");
        urgency.offsetMin = new Vector2(74, 8);
        T(root, "Visual/Panel/UrgencyText").fontSize = 40;
    }

    private static void BuildResourcePanel(RectTransform parent, GameObject barPrefab)
    {
        RectTransform panel = NewRect("ResourcePanel", parent);
        // Directly under the shift timer in the left column.
        Anchor(panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(LeftX, -BarsTop), new Vector2(LeftColumnWidth, BarsHeight));
        Img(panel, PanelBg, false, Rounded());

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset((int)BarsPad, (int)BarsPad, (int)BarsPad, (int)BarsPad);
        vlg.spacing = BarsSpacing;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Order required by design: Shift Penalty, Hunger, Wakefulness.
        AddBar(panel, barPrefab, "ShiftPenaltyBar", "Shift Penalty", PlayerStats.Stat.DistanceFromDismissal, true, PenaltyColor);
        AddBar(panel, barPrefab, "HungerBar", "Hunger", PlayerStats.Stat.Energy, false, HungerColor);
        AddBar(panel, barPrefab, "WakefulnessBar", "Wakefulness", PlayerStats.Stat.Wakefulness, false, WakefulnessColor);
    }

    private static void AddBar(RectTransform parent, GameObject barPrefab, string objectName, string label,
        PlayerStats.Stat stat, bool invert, Color fillColor)
    {
        var bar = (GameObject)PrefabUtility.InstantiatePrefab(barPrefab, parent);
        bar.name = objectName;

        bar.transform.Find("Label").GetComponent<TextMeshProUGUI>().text = label;
        bar.transform.Find("TrackFrame/Track/Fill").GetComponent<Image>().color = fillColor;

        var so = new SerializedObject(bar.GetComponent<ResourceBarView>());
        so.FindProperty("stat").enumValueIndex = (int)stat;
        so.FindProperty("invertDisplay").boolValue = invert;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildShiftTimer(RectTransform parent)
    {
        // Top of the left column, directly above the resource bars and the same width.
        RectTransform panel = NewRect("ShiftTimer", parent);
        Anchor(panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(LeftX, -TimerTop), new Vector2(LeftColumnWidth, TimerHeight));
        Img(panel, PanelBg, false, Rounded());

        RectTransform caption = NewRect("Caption", panel);
        Anchor(caption, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(LeftColumnWidth - 24, 30));
        TextMeshProUGUI captionText = Txt(caption, "SHIFT ENDS IN", 21, TextAlignmentOptions.Center);
        captionText.color = new Color(1f, 1f, 1f, 0.7f);
        captionText.characterSpacing = 4;

        RectTransform time = NewRect("TimeText", panel);
        Stretch(time, 8, 8, 38, 6);
        TextMeshProUGUI timeText = Txt(time, "00:00", 64, TextAlignmentOptions.Center);
        timeText.fontStyle = FontStyles.Bold;

        var view = panel.gameObject.AddComponent<ShiftTimerView>();
        SetRef(view, "timeText", timeText);
    }

    // ---------------------------------------------------------------- reusable bar row

    private static GameObject BuildResourceBar()
    {
        RectTransform root = NewRect("ResourceBar", null);
        root.sizeDelta = new Vector2(BarRowWidth, BarRowHeight);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = BarRowHeight;
        var view = root.gameObject.AddComponent<ResourceBarView>();

        // Label | [=====track=====] | 100% | (!)
        RectTransform label = NewRect("Label", root);
        label.anchorMin = new Vector2(0, 0);
        label.anchorMax = new Vector2(0, 1);
        label.pivot = new Vector2(0, 0.5f);
        label.anchoredPosition = new Vector2(4, 0);
        label.sizeDelta = new Vector2(196, 0);
        Txt(label, "Resource", 26, TextAlignmentOptions.MidlineLeft);

        RectTransform frame = NewRect("TrackFrame", root);
        frame.anchorMin = new Vector2(0, 0.5f);
        frame.anchorMax = new Vector2(1, 0.5f);
        frame.pivot = new Vector2(0.5f, 0.5f);
        frame.offsetMin = new Vector2(206, -14);
        frame.offsetMax = new Vector2(-132, 14);
        Image outline = Img(frame, OutlineIdle, false, Rounded());

        RectTransform track = NewRect("Track", frame);
        Stretch(track, 2, 2, 2, 2);
        Img(track, TrackBg, false, Rounded());

        RectTransform fill = NewRect("Fill", track);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.pivot = new Vector2(0, 0.5f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Img(fill, Color.white, false, Rounded());

        RectTransform value = NewRect("ValueText", root);
        value.anchorMin = new Vector2(1, 0);
        value.anchorMax = new Vector2(1, 1);
        value.pivot = new Vector2(1, 0.5f);
        value.anchoredPosition = new Vector2(-40, 0);
        value.sizeDelta = new Vector2(86, 0);
        TextMeshProUGUI valueText = Txt(value, "100%", 26, TextAlignmentOptions.MidlineRight);

        RectTransform badge = NewRect("DangerBadge", root);
        Anchor(badge, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(30, 30));
        Img(badge, Danger, false, Knob());
        RectTransform bang = NewRect("Bang", badge);
        Stretch(bang, 0, 0, 0, 0);
        Txt(bang, "!", 22, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        badge.gameObject.SetActive(false);

        SetRef(view, "fill", fill);
        SetRef(view, "valueText", valueText);
        SetRef(view, "trackOutline", outline);
        SetRef(view, "dangerBadge", badge.gameObject);
        return root.gameObject;
    }

    // ---------------------------------------------------------------- low-level helpers (mirrors HospitalUIPrefabBuilder)

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Image Img(RectTransform rt, Color color, bool raycast, Sprite sprite)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
        }
        return img;
    }

    private static TextMeshProUGUI Txt(RectTransform rt, string text, float size, TextAlignmentOptions align)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    private static Sprite Rounded() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    private static Sprite Knob() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

    private static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("Missing serialized field: " + field + " on " + target.GetType().Name); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject SaveRoot(GameObject root, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/UI")) AssetDatabase.CreateFolder("Assets", "UI");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/UI", "HUD");
    }
}
