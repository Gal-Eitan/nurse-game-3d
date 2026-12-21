#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// Medical container flow using the real GameplayHUD prefab and the project's item/symptom assets.
/// </summary>
public class MedicalContainerTests
{
    private readonly List<Object> created = new();
    private Keyboard testKeyboard;

    private MedicalContainerUI ui;
    private HeldItemView heldView;
    private NurseItemCarrier carrier;
    private GameObject nurse;
    private TreatmentCatalog catalog;
    private PatientRoster roster;

    private static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.IsNotNull(asset, "Missing " + path);
        return asset;
    }

    private MedicalItemData Item(string file) => Load<MedicalItemData>($"Assets/Data/Items/{file}.asset");
    private SymptomData Symptom(string file) => Load<SymptomData>($"Assets/Data/Symptoms/{file}.asset");

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        catalog = Load<TreatmentCatalog>("Assets/Data/TreatmentCatalog.asset");

        var systems = Track(new GameObject("Systems"));
        systems.AddComponent<PlayerStats>();
        systems.AddComponent<ShiftTimer>();
        systems.AddComponent<PatientRequestTracker>();

        // The "Treats:" lines come from the roster's rules and name only admitted patients' symptoms.
        // A bed for each of Medium's 7 JSON patients, so every symptom (and every item) is in play.
        for (int i = 0; i < 7; i++)
        {
            var bed = Track(new GameObject("Bed " + i));
            bed.AddComponent<BasePatient>().enabled = false; // no automatic requests
        }

        var rosterGo = Track(new GameObject("PatientRoster"));
        rosterGo.SetActive(false);
        roster = rosterGo.AddComponent<PatientRoster>();
        Set(roster, "config", Load<GameConfigSO>("Assets/Data/Levels/MediumGameConfig.asset"));
        rosterGo.SetActive(true);

        nurse = Track(new GameObject("Nurse"));
        carrier = nurse.AddComponent<NurseItemCarrier>();

        var hud = Track(Object.Instantiate(Load<GameObject>("Assets/UI/HUD/GameplayHUD.prefab")));
        ui = hud.GetComponentInChildren<MedicalContainerUI>(true);
        heldView = hud.GetComponentInChildren<HeldItemView>(true);
        yield return null;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();

        if (testKeyboard != null)
        {
            InputSystem.RemoveDevice(testKeyboard);
            testKeyboard = null;
        }

        Cursor.lockState = CursorLockMode.None;
    }

    private MedicalContainer Cabinet(string containerName, params MedicalItemData[] stock)
    {
        var go = Track(new GameObject(containerName));
        go.SetActive(false);
        go.AddComponent<NurseInteractable>();
        var container = go.AddComponent<MedicalContainer>();
        Set(container, "containerName", containerName);
        Set(container, "availableItems", new List<MedicalItemData>(stock));
        go.SetActive(true);
        return container;
    }

    private void OpenWithE(MedicalContainer cabinet) =>
        cabinet.GetComponent<NurseInteractable>().Interact(nurse);

    private MedicalItemButton Entry(string itemName) =>
        ui.VisibleEntries.Single(e => e.ShownName == itemName);

    private const string CartPrefabPath = "Assets/Prefabs/Level/MedicalCart.prefab";

    private MedicalCart Cart() =>
        Track(Object.Instantiate(Load<GameObject>(CartPrefabPath))).GetComponent<MedicalCart>();

    private string PutBackLabel() =>
        ui.transform.GetComponentsInChildren<UnityEngine.UI.Button>(true)
            .Single(b => b.name == "PutBackButton").GetComponentInChildren<TMPro.TMP_Text>(true).text;

    // ------------------------------------------------------------ medical cart

    [UnityTest]
    public IEnumerator Cart_StartsEmpty_AndKeepsWhatIsPutIn()
    {
        MedicalCart cart = Cart();
        Assert.AreEqual("Open Medical Cart", cart.GetComponent<NurseInteractable>().prompt);
        Assert.AreEqual(0, cart.Count);

        OpenWithE(cart);
        yield return null;
        Assert.IsTrue(ui.IsOpen);
        Assert.IsEmpty(ui.VisibleEntries.ToList());
        StringAssert.Contains("empty", ui.ShownMessage);
        ui.Close();

        carrier.TryHold(Item("Paracetamol"));
        OpenWithE(cart);
        yield return null;
        Assert.AreEqual("Put in cart", PutBackLabel());

        ui.PutBack();
        Assert.IsFalse(carrier.IsHolding, "the item left the nurse's hands");
        Assert.AreEqual(1, cart.Count);
        Assert.AreEqual(Item("Paracetamol"), Entry("Paracetamol").Item, "listed at once, with its description");
        StringAssert.Contains($"(1/{cart.Capacity})", ui.ShownMessage);
    }

    [UnityTest]
    public IEnumerator Cart_TakingAnItem_RemovesItFromTheCart()
    {
        MedicalCart cart = Cart();
        foreach (string item in new[] { "Paracetamol", "Water" })
        {
            carrier.TryHold(Item(item));
            OpenWithE(cart);
            yield return null;
            ui.PutBack();
            ui.Close();
            yield return null;
        }
        Assert.AreEqual(2, cart.Count);

        OpenWithE(cart);
        yield return null;
        Entry("Water").Select();
        Assert.AreEqual(Item("Water"), carrier.HeldItem);
        Assert.IsFalse(ui.IsOpen, "taking closes the menu, as at a cabinet");
        Assert.AreEqual(1, cart.Count);

        carrier.Clear();
        OpenWithE(cart);
        yield return null;
        CollectionAssert.AreEqual(new[] { "Paracetamol" }, ui.VisibleEntries.Select(e => e.ShownName).ToArray());
    }

    [UnityTest]
    public IEnumerator Cart_WhenFull_RefusesTheItem_AndItStaysInHand()
    {
        MedicalCart cart = Cart();
        Set(cart, "capacity", 1);
        carrier.TryHold(Item("Paracetamol"));
        OpenWithE(cart);
        yield return null;
        ui.PutBack();
        Assert.IsTrue(cart.IsFull);

        ui.Close();
        yield return null;
        carrier.TryHold(Item("Water"));
        OpenWithE(cart);
        yield return null;
        ui.PutBack();

        Assert.AreEqual(Item("Water"), carrier.HeldItem, "still holding it");
        Assert.AreEqual(1, cart.Count);
        StringAssert.Contains("full", ui.ShownMessage);
    }

    [UnityTest]
    public IEnumerator Cabinet_PutBack_KeepsItsUnlimitedStock_Unchanged()
    {
        MedicalContainer cabinet = Cabinet("Closet", Item("Paracetamol"));
        carrier.TryHold(Item("Water"));
        OpenWithE(cabinet);
        yield return null;
        Assert.AreEqual("Put back", PutBackLabel());

        ui.PutBack();
        Assert.IsFalse(carrier.IsHolding);
        CollectionAssert.AreEqual(new[] { "Paracetamol" }, ui.VisibleEntries.Select(e => e.ShownName).ToArray());

        Entry("Paracetamol").Select();
        Assert.AreEqual(Item("Paracetamol"), carrier.HeldItem);
        Assert.AreEqual(1, cabinet.AvailableItems.Count, "taking from a cabinet never uses its stock up");
    }

    // ------------------------------------------------------------ listing

    [UnityTest]
    public IEnumerator Opening_ListsEveryStockedItem_WithDescriptionAndTreatments()
    {
        MedicalContainer cabinet = Cabinet("Supply Closet", catalog.Items.ToArray());
        Assert.AreEqual("Open Supply Closet", cabinet.GetComponent<NurseInteractable>().prompt);

        OpenWithE(cabinet);
        yield return null;

        Assert.IsTrue(ui.IsOpen);
        List<MedicalItemButton> entries = ui.VisibleEntries.ToList();
        Assert.AreEqual(catalog.Items.Count, entries.Count);

        foreach (MedicalItemData item in catalog.Items)
        {
            MedicalItemButton entry = Entry(item.itemName);
            Assert.AreEqual(item.Description, entry.ShownDescription);
            Assert.AreEqual(MedicalItemText.TreatsLine(item, roster.Registry, roster.AdmittedSymptoms), entry.ShownTreats);
            foreach (SymptomData s in roster.Registry.GetTreatableSymptoms(item))
                StringAssert.Contains(s.DisplayName, entry.ShownTreats);
        }

        Assert.AreEqual("Treats: Headache, Fever", Entry("Paracetamol").ShownTreats);
    }

    [UnityTest]
    public IEnumerator Take_PutsItemInHands_AndClosesMenu()
    {
        MedicalContainer cabinet = Cabinet("Closet", Item("Paracetamol"), Item("Water"));
        OpenWithE(cabinet);
        yield return null;

        Entry("Water").Select();
        yield return null;

        Assert.AreEqual(Item("Water"), carrier.HeldItem);
        Assert.IsFalse(ui.IsOpen);
        Assert.AreEqual("Water", heldView.ShownText);
    }

    [UnityTest]
    public IEnumerator HandsFull_BlocksTake_UntilPutBack()
    {
        carrier.TryHold(Item("Bandage"));
        MedicalContainer cabinet = Cabinet("Closet", Item("Paracetamol"));
        OpenWithE(cabinet);
        yield return null;

        Entry("Paracetamol").Select();
        Assert.IsTrue(ui.IsOpen, "menu stays open");
        Assert.AreEqual(Item("Bandage"), carrier.HeldItem, "still holding the first item");
        StringAssert.Contains("hands are full", ui.ShownMessage);

        ui.PutBack();
        Assert.IsFalse(carrier.IsHolding);
        Assert.AreEqual("Hands free", heldView.ShownText);

        Entry("Paracetamol").Select();
        Assert.AreEqual(Item("Paracetamol"), carrier.HeldItem);
    }

    [UnityTest]
    public IEnumerator OpenMenu_FreesCursor_ButDoesNotPauseTime()
    {
        BasePatient patient = Patient();
        yield return null;
        patient.GenerateSpecificRequest(Symptom("Fever"));
        Cursor.lockState = CursorLockMode.Locked;

        OpenWithE(Cabinet("Closet", Item("Paracetamol")));
        float before = patient.RemainingTime;
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "cursor freed for clicking");

        yield return new WaitForSeconds(0.25f);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.Less(patient.RemainingTime, before, "requests keep counting down");

        ui.Close();
        Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState, "cursor restored");
    }

    private void PerformCloseKey() =>
        typeof(MedicalContainerUI)
            .GetMethod("OnClosePerformed", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(ui, new object[] { default(InputAction.CallbackContext) });

    [UnityTest]
    public IEnumerator CloseKey_IgnoredOnOpeningFrame_AndCannotReopenOnClosingFrame()
    {
        MedicalContainer cabinet = Cabinet("Closet", Item("Water"));

        OpenWithE(cabinet);
        PerformCloseKey(); // the same [E] press that opened it
        Assert.IsTrue(ui.IsOpen, "opening key press does not close the menu");

        yield return null;
        PerformCloseKey();
        Assert.IsFalse(ui.IsOpen, "close key closes on a later frame");

        OpenWithE(cabinet); // what the FPS controller would do with the same [E] press
        Assert.IsFalse(ui.IsOpen, "closing key press does not reopen the menu");

        yield return null;
        OpenWithE(cabinet);
        Assert.IsTrue(ui.IsOpen, "reopens normally on the next frame");
    }

    [UnityTest]
    public IEnumerator WithFpsController_MenuTakesUIFocus_AndReleasesItOnClose()
    {
        var fpsNurse = Track(new GameObject("FpsNurse"));
        fpsNurse.SetActive(false);
        fpsNurse.AddComponent<CharacterController>();
        var controller = fpsNurse.AddComponent<NurseFPSController>();
        controller.snapToSpawn = false;
        fpsNurse.AddComponent<NurseItemCarrier>();
        fpsNurse.SetActive(true);
        yield return null;
        Assert.IsFalse(controller.HasUIFocus);

        MedicalContainer cabinet = Cabinet("Closet", Item("Water"));
        cabinet.GetComponent<NurseInteractable>().Interact(fpsNurse);
        Assert.IsTrue(ui.IsOpen);
        Assert.IsTrue(controller.HasUIFocus, "controller pauses look/move/interact while the menu is open");
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState);

        Entry("Water").Select(); // Take closes the menu
        Assert.IsFalse(controller.HasUIFocus, "focus released");
        Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState, "cursor locked again for mouse-look");
    }

    [UnityTest]
    public IEnumerator Wheel_ScrollsList_AndReopeningStartsAtTop()
    {
        MedicalContainer cabinet = Cabinet("Closet", catalog.Items.ToArray());
        OpenWithE(cabinet);
        yield return null;
        Assert.AreEqual(1f, ui.ScrollPosition, 0.001f);

        ui.ScrollWheel(-120f); // one notch down (what Update does with the wheel's value)
        float oneNotch = ui.ScrollPosition;
        Assert.Less(oneNotch, 1f, "wheel down scrolls");

        ui.ScrollWheel(-360f); // three notches
        Assert.Less(ui.ScrollPosition, oneNotch);

        ui.ScrollWheel(120f);
        Assert.Greater(ui.ScrollPosition, 0f, "wheel up scrolls back");

        ui.ScrollWheel(-12000f);
        Assert.AreEqual(0f, ui.ScrollPosition, 0.001f, "clamped at the bottom");

        ui.Close();
        yield return null;
        OpenWithE(cabinet);
        Assert.AreEqual(1f, ui.ScrollPosition, 0.001f, "reopening starts at the top");

        var scrollRect = ui.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
        Assert.AreEqual(0f, scrollRect.scrollSensitivity, "single scroll path: ScrollRect ignores the wheel");
    }

    [UnityTest]
    public IEnumerator Entries_ArePooled_AcrossContainers()
    {
        OpenWithE(Cabinet("Big", catalog.Items.ToArray()));
        yield return null;
        int pooled = ui.PooledEntryCount;
        ui.Close();
        yield return null;

        OpenWithE(Cabinet("Small", Item("Water"), Item("Bandage")));
        yield return null;

        Assert.AreEqual(pooled, ui.PooledEntryCount, "no new entries created");
        CollectionAssert.AreEqual(new[] { "Water", "Bandage" }, ui.VisibleEntries.Select(e => e.ShownName).ToArray());
    }

    // ------------------------------------------------------------ end to end

    private BasePatient Patient()
    {
        var go = Track(new GameObject("Patient"));
        go.SetActive(false);
        go.AddComponent<NurseInteractable>();
        var p = go.AddComponent<BasePatient>();
        go.AddComponent<PatientTreatmentReceiver>();
        Set(p, "possibleSymptoms", new List<WeightedItem<SymptomData>>());
        p.Admit(null, roster.Registry, TreatmentOutcomeSettings.None()); // the level's rules, but no death chance
        go.SetActive(true);
        p.DisableAutomaticRequests();
        return p;
    }

    [UnityTest]
    public IEnumerator EndToEnd_ReadTreatment_TakeFromCabinet_TreatPatient()
    {
        BasePatient patient = Patient();
        yield return null;
        patient.GenerateSpecificRequest(Symptom("Burn"));

        // The player reads the cabinet: only items whose Treats line names the symptom help.
        MedicalContainer cabinet = Cabinet("Closet", catalog.Items.ToArray());
        OpenWithE(cabinet);
        yield return null;

        MedicalItemButton wrong = ui.VisibleEntries.First(e => !e.ShownTreats.Contains("Burn"));
        wrong.Select();
        patient.GetComponent<NurseInteractable>().Interact(nurse);
        Assert.IsTrue(patient.HasActiveRequest, "wrong item rejected");
        Assert.IsFalse(carrier.IsHolding, "the wrong item was used up");

        OpenWithE(cabinet);
        yield return null;
        ui.VisibleEntries.Single(e => e.ShownTreats.Contains("Burn")).Select();
        patient.GetComponent<NurseInteractable>().Interact(nurse);

        Assert.IsFalse(patient.HasActiveRequest, "treated");
        Assert.IsFalse(carrier.IsHolding, "item used up");
        Assert.AreEqual("Hands free", heldView.ShownText);
    }
}
#endif
