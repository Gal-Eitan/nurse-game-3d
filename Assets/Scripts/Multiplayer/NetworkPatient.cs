using Fusion;
using UnityEngine;

/// <summary>
/// One patient bed in co-op. The state authority (Player 1, the Shared Mode master client) runs the regular
/// BasePatient: requests, deadlines, treatment rules and penalties. It writes the request into networked
/// properties (stable symptom id, time left, a serial per request, how the last one ended, death), which the
/// other player's copy shows through BasePatient's mirror mode. That copy never decides anything itself: a
/// delivered item is relayed by id to the authority, which validates it (request still open, same request,
/// item known) and applies it once, so two players treating the same request can never count it twice.
/// </summary>
[RequireComponent(typeof(BasePatient))]
public class NetworkPatient : NetworkBehaviour, IDeliveryRelay
{
    [Networked] private NetworkString<_32> SymptomId { get; set; }
    [Networked] private float RemainingTime { get; set; }
    [Networked] private int RequestSerial { get; set; }
    [Networked] private int LastEndReason { get; set; }
    [Networked] private NetworkBool Deceased { get; set; }

    private BasePatient patient;
    private PatientTreatmentReceiver receiver;
    private int shownSerial = -1;

    public override void Spawned()
    {
        patient = GetComponent<BasePatient>();
        receiver = GetComponent<PatientTreatmentReceiver>();

        if (Object.HasStateAuthority)
        {
            patient.SetMirror(false);
            patient.RequestCreated += OnRequestCreated;
            patient.RequestResolved += OnResolved;
            patient.RequestExpired += OnExpired;
            patient.Died += OnDied;
            if (patient.HasActiveRequest)
                OnRequestCreated(patient);
        }
        else
        {
            patient.SetMirror(true);
            if (receiver != null)
                receiver.Relay = this;
            ShowState();
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (patient == null)
            return;
        patient.RequestCreated -= OnRequestCreated;
        patient.RequestResolved -= OnResolved;
        patient.RequestExpired -= OnExpired;
        patient.Died -= OnDied;
        if (receiver != null && ReferenceEquals(receiver.Relay, this))
            receiver.Relay = null;
    }

    // ---------------------------------------------------------------- authority: BasePatient -> network

    private void OnRequestCreated(BasePatient _)
    {
        RequestSerial++;
        SymptomId = patient.CurrentSymptom != null ? patient.CurrentSymptom.Id : "";
        RemainingTime = patient.RemainingTime;
    }

    private void OnResolved(BasePatient _) => EndRequest(RequestEndReason.Treated);
    private void OnExpired(BasePatient _) => EndRequest(RequestEndReason.Expired);

    private void OnDied(BasePatient _)
    {
        Deceased = true;
        EndRequest(RequestEndReason.Died);
    }

    private void EndRequest(RequestEndReason reason)
    {
        LastEndReason = (int)reason;
        SymptomId = "";
        RemainingTime = 0f;
    }

    public override void FixedUpdateNetwork()
    {
        if (Object.HasStateAuthority && patient.HasActiveRequest)
            RemainingTime = patient.RemainingTime;
    }

    // ---------------------------------------------------------------- mirror: network -> BasePatient

    public override void Render()
    {
        if (!Object.HasStateAuthority)
            ShowState();
    }

    private void ShowState()
    {
        if (patient == null)
            return;

        if (Deceased)
        {
            patient.MirrorRequestEnded(RequestEndReason.Died);
            return;
        }

        string id = SymptomId.ToString();
        if (string.IsNullOrEmpty(id))
        {
            if (patient.HasActiveRequest)
                patient.MirrorRequestEnded((RequestEndReason)LastEndReason);
            return;
        }

        // A new request we haven't shown yet: close the old one the way it ended, then show the new one.
        if (shownSerial != RequestSerial && patient.HasActiveRequest)
            patient.MirrorRequestEnded((RequestEndReason)LastEndReason);

        SymptomData symptom = patient.FindPossibleSymptom(id);
        if (symptom == null)
        {
            Debug.LogWarning($"Co-op: {patient.PatientName} has no symptom '{id}' in this copy of the level.");
            return;
        }

        patient.MirrorRequest(symptom, RemainingTime);
        shownSerial = RequestSerial;
    }

    // ---------------------------------------------------------------- deliveries

    /// <summary>Mirror copy: the local nurse delivered an item (already taken from their hands).</summary>
    public void Relay(BasePatient _, ItemData item)
    {
        RPC_Deliver(CoopItems.Id(item), RequestSerial);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Deliver(string itemId, int serial, RpcInfo info = default)
    {
        ItemData item = CoopItems.Find(itemId);
        TreatmentOutcome outcome = item == null || serial != RequestSerial || !patient.HasActiveRequest
            ? TreatmentOutcome.NoRequest
            : patient.Deliver(item);
        RPC_DeliveryResult(itemId, (int)outcome, info.Source);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
    private void RPC_DeliveryResult(string itemId, int outcome, PlayerRef deliverer)
    {
        ItemData item = CoopItems.Find(itemId);
        switch ((TreatmentOutcome)outcome)
        {
            case TreatmentOutcome.WrongSurvived:
                patient.MirrorRejected(item, survived: true);
                break;
            case TreatmentOutcome.Died:
                patient.MirrorRejected(item, survived: false);
                break;
            case TreatmentOutcome.NoRequest:
                // Too late (the other nurse treated it, or it expired): the item goes back to the hands it left.
                if (deliverer == Runner.LocalPlayer && item != null)
                {
                    NurseItemCarrier carrier = CoopItems.LocalCarrier();
                    if (carrier != null && !carrier.IsHolding)
                        carrier.TryHold(item);
                }
                break;
        }
    }
}
