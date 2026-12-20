using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Checks the generated HUD prefabs are wired correctly (no missing Inspector references).</summary>
public class HudPrefabTests
{
    private const string HudPath = "Assets/UI/HUD/GameplayHUD.prefab";

    private static GameObject Hud()
    {
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        Assert.IsNotNull(hud, "Missing " + HudPath);
        return hud;
    }

    private static void AssertNoMissingReferences(GameObject root)
    {
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            Assert.IsNotNull(c, $"Missing script under {root.name}");
            var so = new SerializedObject(c);
            SerializedProperty p = so.GetIterator();
            while (p.NextVisible(true))
            {
                if (p.propertyType != SerializedPropertyType.ObjectReference)
                    continue;

                bool broken = p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0;
                Assert.IsFalse(broken, $"Broken reference {c.GetType().Name}.{p.propertyPath} on {c.name}");
            }
        }
    }

    private static void AssertFieldsAssigned(Object component, params string[] fields)
    {
        var so = new SerializedObject(component);
        foreach (string f in fields)
        {
            SerializedProperty p = so.FindProperty(f);
            Assert.IsNotNull(p, $"{component.GetType().Name} has no field {f}");
            Assert.IsNotNull(p.objectReferenceValue, $"{component.GetType().Name}.{f} is not assigned");
        }
    }

    [Test]
    public void HudPrefabs_HaveNoMissingReferences()
    {
        foreach (string path in new[] { HudPath, "Assets/UI/HUD/ResourceBar.prefab", "Assets/UI/HUD/PatientBubble.prefab", "Assets/UI/HUD/PatientMonitorRow.prefab", "Assets/UI/HUD/MedicalItemEntry.prefab" })
            AssertNoMissingReferences(AssetDatabase.LoadAssetAtPath<GameObject>(path));
    }

    [Test]
    public void Hud_ScalesWithScreenSize()
    {
        var scaler = Hud().GetComponent<CanvasScaler>();
        Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
        Assert.AreEqual(new Vector2(1920, 1080), scaler.referenceResolution);
    }

    [Test]
    public void ResourceBars_AreInRequiredOrder()
    {
        string[] order = Hud().GetComponentsInChildren<ResourceBarView>(true)
            .Select(b => b.transform.Find("Label").GetComponent<TMPro.TMP_Text>().text).ToArray();
        CollectionAssert.AreEqual(new[] { "Shift Penalty", "Hunger", "Wakefulness" }, order);
    }

    [Test]
    public void PatientMonitor_IsWired_ClosedByDefault_BoundToR()
    {
        var monitor = Hud().GetComponentInChildren<PatientMonitorPanel>(true);
        Assert.IsNotNull(monitor);
        AssertFieldsAssigned(monitor, "window", "content", "scrollRect", "rowPrefab", "emptyState", "countText", "hintText");

        var so = new SerializedObject(monitor);
        Assert.IsFalse(((GameObject)so.FindProperty("window").objectReferenceValue).activeSelf, "window hidden by default");
        Assert.IsFalse(so.FindProperty("startOpen").boolValue);

        var toggle = (InputAction)typeof(PatientMonitorPanel)
            .GetField("toggleAction", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(monitor);
        Assert.AreEqual("<Keyboard>/r", toggle.bindings[0].path);
    }

    [Test]
    public void PatientMonitorRow_IsWired()
    {
        var row = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/HUD/PatientMonitorRow.prefab").GetComponent<PatientMonitorRow>();
        AssertFieldsAssigned(row, "nameText", "roomText", "symptomText", "urgencyText", "urgencyStrip", "timeFill", "timeFillImage", "timeText");
    }

    [Test]
    public void MedicalContainer_IsWired_ClosedByDefault_ClosesWithEOrEscape()
    {
        var ui = Hud().GetComponentInChildren<MedicalContainerUI>(true);
        Assert.IsNotNull(ui);
        AssertFieldsAssigned(ui, "menuPanel", "itemListContent", "itemButtonPrefab", "titleText", "holdingText", "putBackButton", "closeButton", "messageText", "scrollRect");

        System.Func<string, string[]> paths = f => ((InputAction)typeof(MedicalContainerUI)
            .GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui)).bindings.Select(b => b.path).ToArray();
        CollectionAssert.AreEqual(new[] { "<Mouse>/scroll/y" }, paths("wheelAction"));
        CollectionAssert.AreEquivalent(new[] { "<Keyboard>/upArrow", "<Keyboard>/pageUp" }, paths("scrollUpAction"));
        CollectionAssert.AreEquivalent(new[] { "<Keyboard>/downArrow", "<Keyboard>/pageDown" }, paths("scrollDownAction"));
        Assert.IsFalse(((GameObject)new SerializedObject(ui).FindProperty("menuPanel").objectReferenceValue).activeSelf);

        var close = (InputAction)typeof(MedicalContainerUI)
            .GetField("closeAction", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
        CollectionAssert.AreEquivalent(new[] { "<Keyboard>/e", "<Keyboard>/escape" }, close.bindings.Select(b => b.path).ToArray());

        var entry = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/HUD/MedicalItemEntry.prefab").GetComponent<MedicalItemButton>();
        AssertFieldsAssigned(entry, "itemIcon", "itemName", "itemDescription", "treatsText", "selectButton");

        AssertFieldsAssigned(Hud().GetComponentInChildren<HeldItemView>(true), "icon", "label");
    }

    [Test]
    public void TreatsLine_ListsEverySymptomTheItemTreats()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");
        using var kit = new PatientDataTestKit();
        TreatmentRegistry registry = kit.LoadLevel("Medium").Registry;
        foreach (MedicalItemData item in catalog.Items)
        {
            string line = MedicalItemText.TreatsLine(item, registry);
            StringAssert.StartsWith(MedicalItemText.TreatsPrefix, line);
            Assert.IsNotEmpty(registry.GetTreatableSymptoms(item), item.itemName + " treats something on Medium");
            foreach (SymptomData s in registry.GetTreatableSymptoms(item))
                StringAssert.Contains(s.DisplayName, line, item.itemName);
        }

        var paracetamol = catalog.Items.Single(i => i.itemName == "Paracetamol");
        Assert.AreEqual("Treats: Headache, Fever", MedicalItemText.TreatsLine(paracetamol, registry));
        Assert.AreEqual("Treats: nothing", MedicalItemText.TreatsLine(null, registry));
    }

    [Test]
    public void PatientBubble_And_Feedback_AreWired()
    {
        var bubble = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/HUD/PatientBubble.prefab").GetComponent<ItemBubble>();
        AssertFieldsAssigned(bubble, "visualRoot", "symptomText", "urgencyText", "urgencyMarker", "symptomIcon");

        var feedback = Hud().GetComponentInChildren<PatientFeedbackView>(true);
        AssertFieldsAssigned(feedback, "panel", "messageText", "accent");
    }
}
