using UnityEngine;

/// <summary>
/// 3D port of the 2D PatientItemReceiver: when the nurse interacts ([E]) with this patient,
/// empty hands inspect the symptom and a held medication is delivered (BasePatient.Deliver).
/// A delivered medication is used up whether or not it was the right one.
/// Requires a NurseInteractable (and a collider) on this object or a child.
/// </summary>
[RequireComponent(typeof(BasePatient))]
public class PatientTreatmentReceiver : MonoBehaviour
{
    [SerializeField] private NurseInteractable interactable;

    [Header("Prompts")]
    [SerializeField] private string treatPrompt = "Treat {0}";
    [SerializeField] private string idlePrompt = "Check on {0}";
    [SerializeField] private string deceasedPrompt = "{0} has passed away";

    private BasePatient patient;

    /// <summary>When set, delivered items go here instead of to this copy of the patient (co-op mirrors).</summary>
    public IDeliveryRelay Relay { get; set; }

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
        patient.Died += OnRequestChanged;
        RefreshPrompt();
    }

    private void OnDisable()
    {
        if (interactable != null)
            interactable.onInteractBy.RemoveListener(OnInteract);

        patient.RequestCreated -= OnRequestChanged;
        patient.RequestResolved -= OnRequestChanged;
        patient.RequestExpired -= OnRequestChanged;
        patient.Died -= OnRequestChanged;
    }

    public void OnInteract(GameObject nurse)
    {
        if (nurse == null || !patient.HasActiveRequest)
            return;

        NurseItemCarrier carrier = nurse.GetComponentInParent<NurseItemCarrier>();
        TryReceive(carrier);
    }

    /// <summary>Offers the carrier's item (or empty hands) to the patient. Returns true if the patient was treated.</summary>
    public bool TryReceive(NurseItemCarrier carrier) => Receive(carrier) == TreatmentOutcome.Treated;

    /// <summary>Delivers the carrier's item, or inspects with empty hands; a delivered item is used up.</summary>
    public TreatmentOutcome Receive(NurseItemCarrier carrier)
    {
        ItemData offered = carrier != null ? carrier.HeldItem : null;

        // Someone else simulates this patient: hand the item over; the outcome arrives through the relay.
        if (offered != null && Relay != null && patient.HasActiveRequest && !patient.IsDeceased)
        {
            carrier.TakeHeldItem();
            Relay.Relay(patient, offered);
            return TreatmentOutcome.Relayed;
        }

        TreatmentOutcome outcome = patient.Deliver(offered);

        if (offered != null && outcome != TreatmentOutcome.NoRequest)
            carrier.TakeHeldItem();

        return outcome;
    }

    private void OnRequestChanged(BasePatient _) => RefreshPrompt();

    private void RefreshPrompt()
    {
        if (interactable == null || patient == null)
            return;

        interactable.prompt = string.Format(
            patient.IsDeceased ? deceasedPrompt : patient.HasActiveRequest ? treatPrompt : idlePrompt,
            patient.PatientName);
    }
}
