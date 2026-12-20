using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public class PatientMonitorTests
{
    private readonly List<Object> created = new();
    private Keyboard testKeyboard;

    private SymptomData headache, fever;
    private MedicalItemData paracetamol;
    private TreatmentRegistry rules;
    private PatientRequestTracker tracker;
    private PatientMonitorPanel panel;
    private GameObject window, emptyState;
    private RectTransform content;
    private TMP_Text hintText, countText;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        headache = Track(Symptom("Headache"));
        fever = Track(Symptom("Fever"));
        paracetamol = Track(Item("Paracetamol"));
        rules = new TreatmentRegistry();
        rules.Define(headache, new[] { paracetamol });
        rules.Define(fever, new[] { paracetamol });
        Track(new GameObject("Stats")).AddComponent<PlayerStats>();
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
    }

    // ------------------------------------------------------------ helpers

    private T Track<T>(T o) where T : Object { created.Add(o); return o; }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(f, "missing field " + field);
        f.SetValue(target, value);
    }

    private static SymptomData Symptom(string id)
    {
        var s = ScriptableObject.CreateInstance<SymptomData>();
        s.name = id;
        return s;
    }

    private static MedicalItemData Item(string name)
    {
        var item = ScriptableObject.CreateInstance<MedicalItemData>();
        item.name = name;
        item.itemName = name;
        return item;
    }

    private BasePatient Patient(string patientName, float duration = 100f, bool runUpdate = false)
    {
        var go = Track(new GameObject(patientName));
        go.SetActive(false);
        var p = go.AddComponent<BasePatient>();
        Set(p, "patientName", patientName);
        Set(p, "roomName", "Room " + patientName);
        Set(p, "requestDuration", duration);
        Set(p, "possibleSymptoms", new List<WeightedItem<SymptomData>>());
        p.Admit(null, rules, TreatmentOutcomeSettings.None());
        p.enabled = runUpdate;
        go.SetActive(true);
        p.DisableAutomaticRequests();
        return p;
    }

    private static TMP_Text Text(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<TextMeshProUGUI>();
    }

    /// <summary>Builds tracker + panel in code (prefab wiring is covered by an EditMode test).</summary>
    private void CreateMonitor()
    {
        tracker = Track(new GameObject("Tracker")).AddComponent<PatientRequestTracker>();

        var root = Track(new GameObject("Monitor", typeof(RectTransform)));
        root.SetActive(false);
        panel = root.AddComponent<PatientMonitorPanel>();

        window = new GameObject("Window", typeof(RectTransform));
        window.transform.SetParent(root.transform, false);
        content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
        content.SetParent(window.transform, false);
        emptyState = new GameObject("Empty");
        emptyState.transform.SetParent(window.transform, false);
        countText = Text(window.transform, "Count");
        hintText = Text(root.transform, "Hint");

        var template = Track(new GameObject("RowTemplate", typeof(RectTransform)));
        template.SetActive(false);
        var row = template.AddComponent<PatientMonitorRow>();
        foreach (string f in new[] { "nameText", "roomText", "symptomText", "urgencyText", "timeText" })
            Set(row, f, Text(template.transform, f));

        Set(panel, "tracker", tracker);
        Set(panel, "window", window);
        Set(panel, "content", content);
        Set(panel, "rowPrefab", row);
        Set(panel, "emptyState", emptyState);
        Set(panel, "countText", countText);
        Set(panel, "hintText", hintText);
        root.SetActive(true);
    }

    private List<PatientMonitorRow> Rows => panel.VisibleRows.ToList();

    // ------------------------------------------------------------ toggle

    [UnityTest]
    public IEnumerator ClosedByDefault_WithPersistentHint()
    {
        CreateMonitor();
        yield return null;

        Assert.IsFalse(panel.IsOpen);
        StringAssert.Contains("R", hintText.text);
        StringAssert.Contains("Patient Monitor", hintText.text);
        StringAssert.Contains("(0)", hintText.text);
    }

    [UnityTest]
    public IEnumerator OpenPanel_DoesNotPauseGameplay()
    {
        CreateMonitor();
        var timer = Track(new GameObject("Timer")).AddComponent<ShiftTimer>();
        BasePatient p = Patient("Ann", 100f, runUpdate: true);
        yield return null;
        p.GenerateSpecificRequest(headache);

        CursorLockMode lockBefore = Cursor.lockState;
        panel.Open();
        float patientBefore = p.RemainingTime;
        float shiftBefore = timer.RemainingSeconds;

        yield return new WaitForSeconds(0.3f);

        Assert.IsTrue(panel.IsOpen);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.Less(p.RemainingTime, patientBefore, "request timer keeps running");
        Assert.Less(timer.RemainingSeconds, shiftBefore, "shift timer keeps running");
        Assert.AreEqual(lockBefore, Cursor.lockState, "cursor untouched");
    }

    // ------------------------------------------------------------ entries

    [UnityTest]
    public IEnumerator NewRequest_AppearsWithSymptom_NotTreatment()
    {
        CreateMonitor();
        BasePatient p = Patient("Ann", 75f);
        yield return null;
        Assert.IsTrue(emptyState.activeSelf, "empty state before any request");

        p.GenerateSpecificRequest(headache);
        yield return null; // rebuild happens in LateUpdate

        Assert.AreEqual(1, Rows.Count);
        PatientMonitorRow row = Rows[0];
        Assert.AreEqual("Ann", row.ShownName);
        Assert.AreEqual("Headache", row.ShownSymptom);
        Assert.AreEqual(PatientProfile.SeverityLabel(p.CurrentSeverity), row.ShownSeverity, "same severity as the inspection panel");
        StringAssert.Contains(row.ShownSeverity, row.AllText());
        Assert.AreEqual("Stable", row.ShownUrgency);
        Assert.AreEqual("1:15", row.ShownTime);
        StringAssert.Contains("Room Ann", row.AllText());
        StringAssert.DoesNotContain("Paracetamol", row.AllText());
        Assert.IsFalse(emptyState.activeSelf);
        Assert.AreEqual("1 patient", countText.text);
        StringAssert.Contains("(1)", hintText.text);
    }

    [UnityTest]
    public IEnumerator Rows_SortedByUrgency_ThenRemainingTime()
    {
        CreateMonitor();
        BasePatient a = Patient("A"), b = Patient("B"), c = Patient("C"), d = Patient("D");
        yield return null;

        foreach (BasePatient p in new[] { a, b, c, d })
            p.GenerateSpecificRequest(fever);

        a.Tick(50f); // 50% left -> Moderate
        b.Tick(70f); // 30% left -> Urgent
        c.Tick(45f); // 55% left -> Moderate
        d.Tick(10f); // 90% left -> Stable
        yield return null;

        CollectionAssert.AreEqual(new[] { "B", "A", "C", "D" }, Rows.Select(r => r.ShownName).ToArray());
        CollectionAssert.AreEqual(new[] { "Urgent", "Moderate", "Moderate", "Stable" }, Rows.Select(r => r.ShownUrgency).ToArray());
    }

    [UnityTest]
    public IEnumerator UrgencyChange_UpdatesLabel_AndResorts()
    {
        CreateMonitor();
        BasePatient a = Patient("A"), b = Patient("B");
        yield return null;
        a.GenerateSpecificRequest(fever);
        b.GenerateSpecificRequest(headache);
        a.Tick(1f);
        yield return null;
        Assert.AreEqual("A", Rows[0].ShownName, "A has less time left");

        b.Tick(90f); // B -> Critical
        yield return null;

        Assert.AreEqual("B", Rows[0].ShownName);
        Assert.AreEqual("Critical", Rows[0].ShownUrgency);
        Assert.AreEqual("Stable", Rows[1].ShownUrgency);
    }

    [UnityTest]
    public IEnumerator ResolvedAndExpired_AreRemoved_EmptyStateReturns()
    {
        CreateMonitor();
        BasePatient a = Patient("A", 10f), b = Patient("B", 10f);
        yield return null;
        a.GenerateSpecificRequest(headache);
        b.GenerateSpecificRequest(fever);
        yield return null;
        Assert.AreEqual(2, Rows.Count);

        a.TryTreat(paracetamol);
        yield return null;
        CollectionAssert.AreEqual(new[] { "B" }, Rows.Select(r => r.ShownName).ToArray());

        b.Tick(11f);
        yield return null;
        Assert.AreEqual(0, Rows.Count);
        Assert.IsTrue(emptyState.activeSelf);
        Assert.AreEqual("0 patients", countText.text);
    }

    [UnityTest]
    public IEnumerator Rows_ArePooled_NotRecreated()
    {
        CreateMonitor();
        BasePatient[] ps = { Patient("A"), Patient("B"), Patient("C") };
        yield return null;

        foreach (BasePatient p in ps) p.GenerateSpecificRequest(fever);
        yield return null;
        Assert.AreEqual(3, panel.PooledRowCount);
        var firstInstances = content.Cast<Transform>().ToList();

        foreach (BasePatient p in ps) p.TryTreat(paracetamol);
        yield return null;
        ps[0].GenerateSpecificRequest(headache);
        ps[1].GenerateSpecificRequest(headache);
        yield return null;

        Assert.AreEqual(3, panel.PooledRowCount);
        Assert.AreEqual(3, content.childCount);
        CollectionAssert.AreEquivalent(firstInstances, content.Cast<Transform>().ToList(), "same row objects reused");
        Assert.AreEqual(2, Rows.Count);
    }

    [UnityTest]
    public IEnumerator RequestWithoutDeadline_ShowsNoLimit_AndSortsLast()
    {
        CreateMonitor();
        BasePatient timed = Patient("Timed"), untimed = Patient("Untimed");
        yield return null;
        untimed.GenerateSpecificRequest(fever, withDeadline: false);
        timed.GenerateSpecificRequest(headache);
        yield return null;

        CollectionAssert.AreEqual(new[] { "Timed", "Untimed" }, Rows.Select(r => r.ShownName).ToArray());
        Assert.AreEqual("No limit", Rows[1].ShownTime);
    }

    [UnityTest]
    public IEnumerator TrackerSeesPatientsInEveryRoom_NotJustNearby()
    {
        CreateMonitor();
        BasePatient near = Patient("Near"), far = Patient("Far");
        far.transform.position = new Vector3(500f, 0f, 500f);
        yield return null;
        near.GenerateSpecificRequest(fever);
        far.GenerateSpecificRequest(headache);
        yield return null;

        CollectionAssert.AreEquivalent(new[] { "Near", "Far" }, Rows.Select(r => r.ShownName).ToArray());
    }
}
