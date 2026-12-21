using System;
using System.Collections.Generic;
using UnityEngine;

public enum RequestEndReason
{
    Treated,
    Expired,
    /// <summary>A wrong treatment killed the patient.</summary>
    Died,
    /// <summary>The patient left the level (destroyed / unregistered) with a request open.</summary>
    Removed
}

/// <summary>
/// Scene-level view of every patient's request. Patients remain the single source of truth;
/// this only listens to their events and keeps the list of active requests for UI to read.
/// Place one per level (e.g. on a GameSystems object). Not a singleton.
/// </summary>
public class PatientRequestTracker : MonoBehaviour
{
    [Tooltip("Most patients that can need the nurse at the same time. A patient due to request while the " +
             "limit is reached asks again after its next interval. 0 = no limit.")]
    [SerializeField, Min(0)] private int maxSimultaneousRequests = 0;

    private readonly List<BasePatient> patients = new();
    private readonly List<BasePatient> activeRequests = new();

    public IReadOnlyList<BasePatient> Patients => patients;
    public IReadOnlyList<BasePatient> ActiveRequests => activeRequests;
    public int MaxSimultaneousRequests => maxSimultaneousRequests;

    /// <summary>False while the level's limit on simultaneous requests is reached.</summary>
    public bool HasFreeRequestSlot => maxSimultaneousRequests <= 0 || activeRequests.Count < maxSimultaneousRequests;

    public event Action<BasePatient> RequestAdded;
    public event Action<BasePatient> RequestUpdated;
    public event Action<BasePatient, RequestEndReason> RequestRemoved;
    public event Action<BasePatient, ItemData> TreatmentRejected;
    public event Action<BasePatient> PatientInspected;
    public event Action<BasePatient, ItemData> WrongTreatmentSurvived;
    public event Action<BasePatient> PatientDied;

    private void OnEnable()
    {
        foreach (BasePatient patient in FindObjectsByType<BasePatient>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Register(patient);
    }

    private void OnDisable()
    {
        foreach (BasePatient patient in patients)
            Unsubscribe(patient);

        patients.Clear();
        activeRequests.Clear();
    }

    /// <summary>Call for patients spawned after the level starts.</summary>
    public void Register(BasePatient patient)
    {
        if (patient == null || patients.Contains(patient))
            return;

        patients.Add(patient);
        patient.RequestCreated += OnRequestCreated;
        patient.UrgencyChanged += OnUrgencyChanged;
        patient.RequestResolved += OnRequestResolved;
        patient.RequestExpired += OnRequestExpired;
        patient.TreatmentRejected += OnTreatmentRejected;
        patient.Inspected += OnInspected;
        patient.WrongTreatmentSurvived += OnWrongTreatmentSurvived;
        patient.Died += OnDied;

        if (patient.HasActiveRequest)
            OnRequestCreated(patient);
    }

    public void Unregister(BasePatient patient)
    {
        if (patient == null || !patients.Remove(patient))
            return;

        Unsubscribe(patient);

        if (activeRequests.Remove(patient))
            RequestRemoved?.Invoke(patient, RequestEndReason.Removed);
    }

    private void Unsubscribe(BasePatient patient)
    {
        if (patient == null)
            return;

        patient.RequestCreated -= OnRequestCreated;
        patient.UrgencyChanged -= OnUrgencyChanged;
        patient.RequestResolved -= OnRequestResolved;
        patient.RequestExpired -= OnRequestExpired;
        patient.TreatmentRejected -= OnTreatmentRejected;
        patient.Inspected -= OnInspected;
        patient.WrongTreatmentSurvived -= OnWrongTreatmentSurvived;
        patient.Died -= OnDied;
    }

    private void OnRequestCreated(BasePatient patient)
    {
        if (activeRequests.Contains(patient))
            return;

        activeRequests.Add(patient);
        RequestAdded?.Invoke(patient);
    }

    private void OnUrgencyChanged(BasePatient patient, UrgencyLevel level)
    {
        RequestUpdated?.Invoke(patient);
    }

    private void OnRequestResolved(BasePatient patient) => End(patient, RequestEndReason.Treated);

    private void OnRequestExpired(BasePatient patient) => End(patient, RequestEndReason.Expired);

    private void End(BasePatient patient, RequestEndReason reason)
    {
        if (activeRequests.Remove(patient))
            RequestRemoved?.Invoke(patient, reason);
    }

    private void OnTreatmentRejected(BasePatient patient, ItemData item)
    {
        TreatmentRejected?.Invoke(patient, item);
    }

    private void OnInspected(BasePatient patient) => PatientInspected?.Invoke(patient);

    private void OnWrongTreatmentSurvived(BasePatient patient, ItemData item) => WrongTreatmentSurvived?.Invoke(patient, item);

    private void OnDied(BasePatient patient)
    {
        End(patient, RequestEndReason.Died);
        PatientDied?.Invoke(patient);
    }
}
