using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class TreatmentDataTests
{
    private const string ProjectCatalogPath = "Assets/Data/TreatmentCatalog.asset";

    private readonly List<Object> created = new();

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            Object.DestroyImmediate(o);
        created.Clear();
    }

    // ------------------------------------------------------------ helpers

    private SymptomData Symptom(string name)
    {
        var s = ScriptableObject.CreateInstance<SymptomData>();
        s.name = name;
        created.Add(s);
        return s;
    }

    private MedicalItemData Item(string name, params SymptomData[] treats)
    {
        var item = ScriptableObject.CreateInstance<MedicalItemData>();
        item.name = name;
        item.itemName = name;
        SetList(item, "treatedSymptoms", treats);
        created.Add(item);
        return item;
    }

    private TreatmentCatalog Catalog(MedicalItemData[] items, SymptomData[] symptoms)
    {
        var catalog = ScriptableObject.CreateInstance<TreatmentCatalog>();
        SetList(catalog, "items", items);
        SetList(catalog, "symptoms", symptoms);
        created.Add(catalog);
        return catalog;
    }

    private static void SetList(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty(field);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------ rules

    [Test]
    public void Item_TreatsOnlyListedSymptoms()
    {
        SymptomData headache = Symptom("Headache");
        SymptomData rash = Symptom("Rash");
        MedicalItemData paracetamol = Item("Paracetamol", headache);

        Assert.IsTrue(paracetamol.Treats(headache));
        Assert.IsFalse(paracetamol.Treats(rash));
        Assert.IsFalse(paracetamol.Treats(null));
    }

    [Test]
    public void Symptom_IsTreatedBy_RequiresMedicalItem()
    {
        SymptomData fever = Symptom("Fever");
        MedicalItemData paracetamol = Item("Paracetamol", fever);
        var plainItem = ScriptableObject.CreateInstance<ItemData>();
        created.Add(plainItem);

        Assert.IsTrue(fever.IsTreatedBy(paracetamol));
        Assert.IsFalse(fever.IsTreatedBy(plainItem));
        Assert.IsFalse(fever.IsTreatedBy(null));
    }

    [Test]
    public void Catalog_SupportsManyToMany()
    {
        SymptomData headache = Symptom("Headache");
        SymptomData fever = Symptom("Fever");
        SymptomData dehydration = Symptom("Dehydration");
        MedicalItemData paracetamol = Item("Paracetamol", headache, fever);
        MedicalItemData water = Item("Water", dehydration);
        MedicalItemData ivBag = Item("IV Bag", dehydration);
        TreatmentCatalog catalog = Catalog(
            new[] { paracetamol, water, ivBag },
            new[] { headache, fever, dehydration });

        CollectionAssert.AreEquivalent(new[] { water, ivBag }, catalog.GetTreatmentsFor(dehydration));
        CollectionAssert.AreEquivalent(new[] { paracetamol }, catalog.GetTreatmentsFor(headache));
        CollectionAssert.AreEquivalent(new[] { paracetamol }, catalog.GetTreatmentsFor(fever));
        CollectionAssert.IsEmpty(catalog.GetTreatmentsFor(null));
        CollectionAssert.IsEmpty(catalog.Validate());
    }

    [Test]
    public void Catalog_ReusesResultListWithoutStaleEntries()
    {
        SymptomData a = Symptom("A");
        SymptomData b = Symptom("B");
        MedicalItemData itemA = Item("ItemA", a);
        MedicalItemData itemB = Item("ItemB", b);
        TreatmentCatalog catalog = Catalog(new[] { itemA, itemB }, new[] { a, b });

        var results = new List<MedicalItemData>();
        catalog.GetTreatmentsFor(a, results);
        catalog.GetTreatmentsFor(b, results);

        CollectionAssert.AreEqual(new[] { itemB }, results);
    }

    [Test]
    public void Catalog_Validate_ReportsDataProblems()
    {
        SymptomData orphan = Symptom("Orphan");
        SymptomData outside = Symptom("Outside");
        MedicalItemData useless = Item("Useless");
        MedicalItemData wrongCatalog = Item("WrongCatalog", outside);
        TreatmentCatalog catalog = Catalog(new[] { useless, wrongCatalog }, new[] { orphan });

        List<string> issues = catalog.Validate();

        Assert.That(issues.Any(i => i.Contains("'Orphan' has no treatment")), string.Join("\n", issues));
        Assert.That(issues.Any(i => i.Contains("'Useless' treats no symptoms")), string.Join("\n", issues));
        Assert.That(issues.Any(i => i.Contains("not in this catalog")), string.Join("\n", issues));
    }

    [Test]
    public void Catalog_Validate_ReportsDuplicateSymptomIds()
    {
        SymptomData first = Symptom("Same");
        SymptomData second = Symptom("Same");
        TreatmentCatalog catalog = Catalog(new[] { Item("Cure", first, second) }, new[] { first, second });

        Assert.That(catalog.Validate().Any(i => i.Contains("id 'Same'")));
    }

    // ------------------------------------------------------------ project data

    private static TreatmentCatalog LoadProjectCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>(ProjectCatalogPath);
        Assert.IsNotNull(catalog, "Missing " + ProjectCatalogPath);
        return catalog;
    }

    [Test]
    public void ProjectCatalog_IsValid()
    {
        List<string> issues = LoadProjectCatalog().Validate();
        Assert.IsEmpty(issues, string.Join("\n", issues));
    }

    [Test]
    public void ProjectCatalog_ItemsHavePlayerFacingInfo()
    {
        foreach (MedicalItemData item in LoadProjectCatalog().Items)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.itemName), item.name + " name");
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Description), item.name + " description");
            Assert.IsNotNull(item.icon, item.name + " icon");
        }

        foreach (SymptomData symptom in LoadProjectCatalog().Symptoms)
            Assert.IsFalse(string.IsNullOrWhiteSpace(symptom.Description), symptom.name + " description");
    }

    [Test]
    public void ProjectCatalog_MatchesDesignExamples()
    {
        TreatmentCatalog catalog = LoadProjectCatalog();
        SymptomData Find(string id) => catalog.Symptoms.Single(s => s.Id == id);
        MedicalItemData Named(string n) => catalog.Items.Single(i => i.itemName == n);

        Assert.IsTrue(Named("Paracetamol").Treats(Find("Headache")));
        Assert.IsTrue(Named("Paracetamol").Treats(Find("Fever")));
        Assert.IsTrue(Named("Water").Treats(Find("Dehydration")));

        Assert.That(catalog.Items.Any(i => i.TreatedSymptoms.Count > 1), "some item should treat several symptoms");
        Assert.That(catalog.Symptoms.Any(s => catalog.GetTreatmentsFor(s).Count > 1), "some symptom should have several treatments");
    }
}
