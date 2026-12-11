using UnityEngine;

/// <summary>
/// 3D port of the 2D PatientItemReceiver: when the nurse interacts ([E]) with this patient,
/// the held item is offered as treatment and only consumed if it treats the current symptom.
/// Requires a NurseInteractable (and a collider) on this object or a child.
/// </summary>
[RequireComponent(typeof(BasePatient))]
public class PatientTreatmentReceiver : MonoBehaviour
{
    [SerializeField] private NurseInteractable interactable;

    [Header("Prompts")]
    [SerializeField] private string treatPrompt = "Treat {0}";
    [SerializeField] private string idlePrompt = "Check on {0}";

    private BasePatient patient;

    private void Awake()
    {
        patient = GetComponent<BasePatient>();

        if (interactable == null)
            interactable = GetComponentInChildren<NurseInteractable>();
    }

    private void OnEnable()
    {
        if (interactable != null)
            interactable.onInteractBy.AddListener(OnInteract);

        patient.RequestCreated += OnRequestChanged;
        patient.RequestResolved += OnRequestChanged;
        patient.RequestExpired += OnRequestChanged;
        RefreshPrompt();
    }

    private void OnDisable()
    {
        if (interactable != null)
            interactable.onInteractBy.RemoveListener(OnInteract);

        patient.RequestCreated -= OnRequestChanged;
        patient.RequestResolved -= OnRequestChanged;
        patient.RequestExpired -= OnRequestChanged;
    }

    public void OnInteract(GameObject nurse)
    {
        if (nurse == null || !patient.HasActiveRequest)
            return;

        NurseItemCarrier carrier = nurse.GetComponentInParent<NurseItemCarrier>();
        TryReceive(carrier);
    }

    /// <summary>Offers the carrier's item to the patient. Returns true if the patient was treated.</summary>
    public bool TryReceive(NurseItemCarrier carrier)
    {
        ItemData offered = carrier != null ? carrier.HeldItem : null;

        if (!patient.TryTreat(offered))
            return false;

        carrier.TakeHeldItem();
        return true;
    }

    private void OnRequestChanged(BasePatient _) => RefreshPrompt();

    private void RefreshPrompt()
    {
        if (interactable == null || patient == null)
            return;

        interactable.prompt = string.Format(
            patient.HasActiveRequest ? treatPrompt : idlePrompt,
            patient.PatientName);
    }
}
