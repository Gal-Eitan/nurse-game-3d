using UnityEngine;

/// <summary>Optional sample: fills the lists and wires "Take" so the medicine moves to the bottom-left panel.</summary>
public class HospitalUIDemo : MonoBehaviour
{
    [SerializeField] private RoomStatusPanel roomStatus;
    [SerializeField] private MedicineCabinetPanel cabinet;
    [SerializeField] private SelectedMedicinePanel selected;

    private void Start()
    {
        cabinet.AddItem(new Medicine("אקמול / Acamol", "Pain and fever relief."));
        cabinet.AddItem(new Medicine("פניצילין / Penicillin", "Antibiotic."));
        cabinet.AddItem(new Medicine("איבופרופן / Ibuprofen", "Anti-inflammatory."));

        roomStatus.AddRoom(new RoomEntry("102, א'", RoomStatus.Critical));
        roomStatus.AddRoom(new RoomEntry("105, ב'", RoomStatus.Warning));
        roomStatus.AddRoom(new RoomEntry("104, ב'", RoomStatus.Normal));

        cabinet.MedicineTaken += m => selected.AddItem(m);
    }
}
