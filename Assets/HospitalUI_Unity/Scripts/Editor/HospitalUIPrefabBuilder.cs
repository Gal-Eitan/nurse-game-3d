using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > Hospital UI > Create Prefabs
/// Builds RoomStatusPanel, MedicineCabinetPanel and SelectedMedicinePanel prefabs
/// (plus their row prefabs) into Assets/UI/Hospital/.
/// Requires TextMeshPro Essentials to be imported.
/// </summary>
public static class HospitalUIPrefabBuilder
{
    private const string Folder = "Assets/UI/Hospital";

    private static readonly Color PanelBg = new Color(0.07f, 0.07f, 0.07f, 0.96f);
    private static readonly Color HeaderBg = new Color(0.02f, 0.02f, 0.02f, 1f);
    private static readonly Color RowBg = new Color(0.10f, 0.10f, 0.10f, 1f);
    private static readonly Color ButtonBg = new Color(0.12f, 0.12f, 0.12f, 1f);
    private static readonly Color TakeBg = new Color(0.10f, 0.26f, 0.30f, 1f);
    private static readonly Color PillColor = new Color(0.5f, 0.78f, 1f, 1f);

    [MenuItem("Tools/Hospital UI/Create Prefabs")]
    public static void Build()
    {
        EnsureFolder();

        MedicineRow medicineRow = SaveRoot(BuildMedicineRow(), "MedicineRow").GetComponent<MedicineRow>();
        RoomRow roomRow = SaveRoot(BuildRoomRow(), "RoomRow").GetComponent<RoomRow>();
        SelectedMedicineRow selectedRow = SaveRoot(BuildSelectedRow(), "SelectedMedicineRow").GetComponent<SelectedMedicineRow>();

        SaveRoot(BuildRoomStatusPanel(roomRow), "RoomStatusPanel");
        SaveRoot(BuildCabinetPanel(medicineRow), "MedicineCabinetPanel");
        SaveRoot(BuildSelectedPanel(selectedRow), "SelectedMedicinePanel");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Hospital UI prefabs created in " + Folder);
    }

    // ---------------------------------------------------------------- panels

    private static GameObject BuildRoomStatusPanel(RoomRow rowPrefab)
    {
        RectTransform root = NewRect("RoomStatusPanel", null);
        Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 332));
        Img(root, PanelBg, true, Rounded());
        var panel = root.gameObject.AddComponent<RoomStatusPanel>();

        BuildHeader(root, "מצב חדרים", 30, 50);
        RectTransform content = BuildScrollView(root, 10, 10, 60, 10);

        SetRef(panel, "content", content);
        SetRef(panel, "rowPrefab", rowPrefab);
        return root.gameObject;
    }

    private static GameObject BuildCabinetPanel(MedicineRow rowPrefab)
    {
        RectTransform root = NewRect("MedicineCabinetPanel", null);
        Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(628, 665));
        Img(root, PanelBg, true, Rounded());
        var panel = root.gameObject.AddComponent<MedicineCabinetPanel>();

        BuildHeader(root, "רשימת תרופות בארון", 36, 60);
        RectTransform content = BuildScrollView(root, 10, 10, 70, 74); // starts EMPTY

        Button take = MakeButton(root, "TakeButton", "קח", 30, TakeBg,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(230, 50));

        // description popup (hidden until a Description button is pressed)
        RectTransform popup = NewRect("DescriptionPopup", root);
        Anchor(popup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 240));
        Img(popup, new Color(0.04f, 0.12f, 0.15f, 1f), true, Rounded());

        RectTransform title = NewRect("Title", popup);
        Anchor(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(400, 36));
        TextMeshProUGUI titleText = Txt(title, "", 26, TextAlignmentOptions.Center);

        RectTransform body = NewRect("Body", popup);
        Stretch(body, 20, 20, 56, 66);
        TextMeshProUGUI bodyText = Txt(body, "", 20, TextAlignmentOptions.TopRight);

        Button close = MakeButton(popup, "CloseButton", "סגור", 20, ButtonBg,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(110, 38));

        SetRef(panel, "content", content);
        SetRef(panel, "rowPrefab", rowPrefab);
        SetRef(panel, "takeButton", take);
        SetRef(panel, "descriptionPopup", popup.gameObject);
        SetRef(panel, "descriptionTitle", titleText);
        SetRef(panel, "descriptionBody", bodyText);
        SetRef(panel, "descriptionCloseButton", close);

        popup.gameObject.SetActive(false);
        return root.gameObject;
    }

    private static GameObject BuildSelectedPanel(SelectedMedicineRow rowPrefab)
    {
        RectTransform root = NewRect("SelectedMedicinePanel", null);
        Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(226, 141));
        Img(root, PanelBg, true, Rounded());
        var panel = root.gameObject.AddComponent<SelectedMedicinePanel>();

        TextMeshProUGUI title = BuildHeader(root, "", 20, 26);
        RectTransform content = BuildScrollView(root, 8, 8, 32, 8);

        SetRef(panel, "content", content);
        SetRef(panel, "rowPrefab", rowPrefab);
        SetRef(panel, "titleText", title);
        return root.gameObject;
    }

    // ---------------------------------------------------------------- rows

    private static GameObject BuildMedicineRow()
    {
        RectTransform root = NewRect("MedicineRow", null);
        root.sizeDelta = new Vector2(580, 48);
        Image bg = Img(root, RowBg, true, Rounded());
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 48;
        var row = root.gameObject.AddComponent<MedicineRow>();

        PillIcon(root, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0));

        RectTransform nameRt = NewRect("NameText", root);
        Stretch(nameRt, 180, 52, 0, 0);
        TextMeshProUGUI nameText = Txt(nameRt, "", 24, TextAlignmentOptions.MidlineRight);

        Button select = MakeButton(root, "SelectButton", "בחר", 18, ButtonBg,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(72, 32));
        Button desc = MakeButton(root, "DescriptionButton", "תיאור", 18, ButtonBg,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(92, 0), new Vector2(80, 32));

        SetRef(row, "nameText", nameText);
        SetRef(row, "selectButton", select);
        SetRef(row, "descriptionButton", desc);
        SetRef(row, "background", bg);
        return root.gameObject;
    }

    private static GameObject BuildRoomRow()
    {
        RectTransform root = NewRect("RoomRow", null);
        root.sizeDelta = new Vector2(300, 44);
        Img(root, RowBg, true, Rounded());
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 44;
        var row = root.gameObject.AddComponent<RoomRow>();

        RectTransform roomRt = NewRect("RoomText", root);
        Stretch(roomRt, 165, 14, 0, 0);
        TextMeshProUGUI roomText = Txt(roomRt, "", 26, TextAlignmentOptions.MidlineRight);

        RectTransform statusRt = NewRect("StatusIcon", root);
        Anchor(statusRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(28, 28));
        Image statusImg = Img(statusRt, Color.red, false, Knob());
        RectTransform bang = NewRect("Bang", statusRt);
        Stretch(bang, 0, 0, 0, 0);
        Txt(bang, "!", 20, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;

        RectTransform group = NewRect("MedicineGroup", root);
        Anchor(group, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(150, 32));
        RectTransform medTextRt = NewRect("MedicineText", group);
        Stretch(medTextRt, 0, 32, 0, 0);
        TextMeshProUGUI medText = Txt(medTextRt, "", 22, TextAlignmentOptions.MidlineRight);
        PillIcon(group, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0));
        group.gameObject.SetActive(false);

        SetRef(row, "roomText", roomText);
        SetRef(row, "statusIconRoot", statusRt.gameObject);
        SetRef(row, "statusImage", statusImg);
        SetRef(row, "medicineGroup", group.gameObject);
        SetRef(row, "medicineText", medText);
        return root.gameObject;
    }

    private static GameObject BuildSelectedRow()
    {
        RectTransform root = NewRect("SelectedMedicineRow", null);
        root.sizeDelta = new Vector2(210, 44);
        Img(root, RowBg, true, Rounded());
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 44;
        var row = root.gameObject.AddComponent<SelectedMedicineRow>();

        PillIcon(root, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0));
        RectTransform nameRt = NewRect("NameText", root);
        Stretch(nameRt, 10, 40, 0, 0);
        TextMeshProUGUI nameText = Txt(nameRt, "", 24, TextAlignmentOptions.MidlineRight);

        SetRef(row, "nameText", nameText);
        return root.gameObject;
    }

    // ---------------------------------------------------------------- shared pieces

    private static TextMeshProUGUI BuildHeader(RectTransform parent, string title, float fontSize, float height)
    {
        RectTransform header = NewRect("Header", parent);
        header.anchorMin = new Vector2(0, 1);
        header.anchorMax = new Vector2(1, 1);
        header.pivot = new Vector2(0.5f, 1);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0, height);
        Img(header, HeaderBg, false, Rounded());

        RectTransform t = NewRect("Title", header);
        Stretch(t, 10, 10, 0, 0);
        return Txt(t, title, fontSize, TextAlignmentOptions.Center);
    }

    /// <summary>ScrollView -> Viewport(Mask) -> Content(VLG + ContentSizeFitter) + vertical Scrollbar. Returns Content.</summary>
    private static RectTransform BuildScrollView(RectTransform parent, float l, float r, float t, float b)
    {
        RectTransform sv = NewRect("ScrollView", parent);
        Stretch(sv, l, r, t, b);
        Img(sv, new Color(0.05f, 0.05f, 0.05f, 1f), true, Rounded());
        var scroll = sv.gameObject.AddComponent<ScrollRect>();

        RectTransform viewport = NewRect("Viewport", sv);
        Stretch(viewport, 0, 0, 0, 0);
        Img(viewport, Color.white, true, null);
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        RectTransform content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 6, 6);
        vlg.spacing = 6;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var csf = content.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // scrollbar
        RectTransform sbRt = NewRect("Scrollbar", sv);
        sbRt.anchorMin = new Vector2(1, 0);
        sbRt.anchorMax = new Vector2(1, 1);
        sbRt.pivot = new Vector2(1, 1);
        sbRt.anchoredPosition = Vector2.zero;
        sbRt.sizeDelta = new Vector2(8, 0);
        Img(sbRt, new Color(1, 1, 1, 0.05f), true, Rounded());
        var sb = sbRt.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;

        RectTransform sliding = NewRect("SlidingArea", sbRt);
        Stretch(sliding, 0, 0, 0, 0);
        RectTransform handle = NewRect("Handle", sliding);
        Stretch(handle, 0, 0, 0, 0);
        Image handleImg = Img(handle, new Color(0.75f, 0.75f, 0.75f, 0.9f), true, Rounded());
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
        return content;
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

    private static void PillIcon(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos)
    {
        RectTransform rt = NewRect("PillIcon", parent);
        Anchor(rt, anchor, pivot, pos, new Vector2(12, 28));
        rt.localRotation = Quaternion.Euler(0, 0, 45);
        Img(rt, PillColor, false, Rounded());
    }

    // ---------------------------------------------------------------- low-level helpers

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
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.isRightToLeftText = true; // Hebrew UI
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
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/UI", "Hospital");
    }
}
