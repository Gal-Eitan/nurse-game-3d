using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static PatientDataTestKit;

/// <summary>The cabinet stock worked out at level start from the admitted patients (CabinetInventoryInitializer).</summary>
public class CabinetInventoryTests
{
    private PatientDataTestKit kit;
    private MedicalItemData medA, medB, medC, medD, unused;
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
        unused = kit.Item("Unused");
        TreatmentCatalog catalog = kit.Catalog(new[] { medA, medB, medC, medD, unused },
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
    public void Inventory_CoversEveryPossibleSymptom_OfTheAdmittedPatients()
    {
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients);

        CollectionAssert.AreEquivalent(new[] { medA, medB, medC, medD }, inventory);
        foreach (PatientProfile patient in data.Patients)
            foreach (PatientSymptom possible in patient.PossibleSymptoms)
                Assert.That(inventory.Any(m => data.Registry.CanTreat(m, possible.Symptom)), possible.Symptom.Id);
    }

    [Test]
    public void Inventory_LeavesOutMedicationsOnlyPatientsWithoutABedNeed()
    {
        // Only the first two patients got a bed; nobody admitted has Nausea, so MedD isn't stocked.
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients.Take(2));
        CollectionAssert.AreEquivalent(new[] { medA, medB, medC }, inventory);
    }

    [Test]
    public void Inventory_IsDeduplicated_AndEveryItemTreatsSomething()
    {
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients);

        CollectionAssert.AllItemsAreUnique(inventory);
        CollectionAssert.DoesNotContain(inventory, unused);
        foreach (MedicalItemData item in inventory)
            Assert.IsNotEmpty(data.Registry.GetTreatableSymptoms(item), item.Id);
    }

    [Test]
    public void Populate_StocksExactlyTheInventory_KeepingEachClosetsRole()
    {
        // The designer split the items: a pharmacy with A, a supply room with C and an unused item.
        MedicalContainer pharmacy = kit.Cabinet("Pharmacy", medA);
        MedicalContainer supply = kit.Cabinet("Supply", medC, unused);
        MedicalCart cart = kit.Container<MedicalCart>("Cart");
        List<MedicalItemData> inventory = CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients);

        CabinetInventoryInitializer.Populate(new MedicalContainer[] { pharmacy, supply, cart }, inventory, supply);

        CollectionAssert.AreEqual(new[] { medA }, pharmacy.AvailableItems);
        CollectionAssert.AreEquivalent(new[] { medC, medB, medD }, supply.AvailableItems,
            "kept C, dropped the item no patient needs, got the unplaced ones as the default closet");
        Assert.IsEmpty(cart.AvailableItems, "the medication cart is never stocked");
        CollectionAssert.AreEquivalent(inventory, pharmacy.AvailableItems.Concat(supply.AvailableItems));
    }

    [Test]
    public void Restock_FromTheRecordedLayout_PutsANewMedicationBackInItsCabinet()
    {
        MedicalContainer pharmacy = kit.Cabinet("Pharmacy", medA, medB);
        MedicalContainer supply = kit.Cabinet("Supply", medD);
        var layout = CabinetInventoryInitializer.AuthoredLayout(new[] { pharmacy, supply });

        CabinetInventoryInitializer.Populate(layout, CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients.Take(1)));
        Assert.IsEmpty(supply.AvailableItems, "the first patient doesn't need MedD");

        CabinetInventoryInitializer.Populate(layout, CabinetInventoryInitializer.BuildInventory(data.Registry, data.Patients));
        CollectionAssert.AreEqual(new[] { medD }, supply.AvailableItems, "MedD goes back where the scene lists it");
    }

    [Test]
    public void Plan_ChangesNothing()
    {
        MedicalContainer closet = kit.Cabinet("Closet", unused);
        var plan = CabinetInventoryInitializer.Plan(new[] { closet }, new[] { medA });

        CollectionAssert.AreEqual(new[] { medA }, plan[closet]);
        CollectionAssert.AreEqual(new[] { unused }, closet.AvailableItems);
    }
}
