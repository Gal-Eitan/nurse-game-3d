using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static PatientDataTestKit;

/// <summary>The level-wide cabinet stock worked out once at level start (CabinetInventoryInitializer).</summary>
public class CabinetInventoryTests
{
    private PatientDataTestKit kit;
    private MedicalItemData medA, medB, medC, medD, distractor1, distractor2;
    private LevelPatientData data;

    [SetUp]
    public void SetUp()
    {
        kit = new PatientDataTestKit();
        SymptomData headache = kit.Symptom("Headache"), fever = kit.Symptom("Fever"),
            nausea = kit.Symptom("Nausea"), musclePain = kit.Symptom("MusclePain");
        medA = kit.Item("MedA");
        medB = kit.Item("MedB");
        medC = kit.Item("MedC");
        medD = kit.Item("MedD");
        distractor1 = kit.Item("Distractor1");
        distractor2 = kit.Item("Distractor2");
        TreatmentCatalog catalog = kit.Catalog(new[] { medA, medB, medC, medD, distractor1, distractor2 },
            new[] { headache, fever, nausea, musclePain });

        // Headache: A, B. Fever: A, C. Nausea: D. Muscle Pain: B.
        data = kit.Load(Json(
            P("First", S("Headache", 1, "MedA", "MedB")),
            P("Second", S("Fever", 2, "MedA", "MedC")),
            P("Never in a bed", S("Nausea", 3, "MedD"), S("MusclePain", 2, "MedB"))), catalog);
        Assert.IsEmpty(data.Errors, string.Join("\n", data.Errors));
    }

    [TearDown]
    public void TearDown() => kit.Dispose();

    [Test]
    public void Inventory_CoversEveryPossibleSymptom_OfEveryEligiblePatient()
    {
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients, null);

        CollectionAssert.AreEquivalent(new[] { medA, medB, medC, medD }, inventory);
        foreach (PatientProfile patient in data.Patients)
            foreach (PatientSymptom possible in patient.PossibleSymptoms)
                Assert.That(inventory.Any(m => data.Registry.CanTreat(m, possible.Symptom)), possible.Symptom.Id);
    }

    [Test]
    public void Inventory_IncludesMedicationsForPatientsWhoNeverSpawn()
    {
        // Only the first two would fit in two beds; the third patient's Nausea still needs MedD.
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients, null);
        CollectionAssert.Contains(inventory, medD);
    }

    [Test]
    public void Inventory_IsDeduplicated()
    {
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(
            data.Registry, data.Patients, new[] { medA, distractor1, distractor1 });

        CollectionAssert.AllItemsAreUnique(inventory);
        Assert.AreEqual(5, inventory.Count);
    }

    [Test]
    public void BaselineDistractors_AreKept()
    {
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(
            data.Registry, data.Patients, new[] { distractor1, distractor2, null });

        CollectionAssert.IsSubsetOf(new[] { distractor1, distractor2 }, inventory);
        Assert.IsEmpty(data.Registry.GetTreatableSymptoms(distractor1), "a distractor treats nothing in this level");
    }

    [Test]
    public void Populate_StocksExactlyTheInventory_KeepingEachClosetsRole()
    {
        // The designer split the items: a pharmacy with A, a supply room with C and an unused item.
        MedicalContainer pharmacy = kit.Cabinet("Pharmacy", medA);
        MedicalContainer supply = kit.Cabinet("Supply", medC, distractor2);
        MedicalCart cart = kit.Container<MedicalCart>("Cart");
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients, new[] { distractor1 });

        CabinetInventoryInitializer.Populate(new MedicalContainer[] { pharmacy, supply, cart }, inventory, supply);

        CollectionAssert.AreEqual(new[] { medA }, pharmacy.AvailableItems);
        CollectionAssert.AreEquivalent(new[] { medC, medB, medD, distractor1 }, supply.AvailableItems,
            "kept C, dropped the item outside the inventory, got the unplaced ones as the default closet");
        Assert.IsEmpty(cart.AvailableItems, "the medication cart is never stocked");
        CollectionAssert.AreEquivalent(inventory, pharmacy.AvailableItems.Concat(supply.AvailableItems));
    }

    [Test]
    public void Plan_ChangesNothing()
    {
        MedicalContainer closet = kit.Cabinet("Closet", distractor2);
        var plan = CabinetInventoryInitializer.Plan(new[] { closet }, new[] { medA });

        CollectionAssert.AreEqual(new[] { medA }, plan[closet]);
        CollectionAssert.AreEqual(new[] { distractor2 }, closet.AvailableItems);
    }
}
