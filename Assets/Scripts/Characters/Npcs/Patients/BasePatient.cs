using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// A patient that periodically presents a symptom. The nurse must deliver an item that
/// treats the symptom (see SymptomData.IsTreatedBy) before the request deadline runs out.
/// Expired requests move the nurse closer to dismissal (PlayerStats.ApplyDismissalPenalty).
/// </summary>
public class BasePatient : MonoBehaviour
{
    [Header("Identity")]
    [Tooltip("Shown in the UI. Defaults to the GameObject name.")]
    [SerializeField] private string patientName;

    [Tooltip("Shown in the UI. Defaults to the parent GameObject name.")]
    [SerializeField] private string roomName;

    [Header("Debug (Editor / development builds only)")]
    [SerializeField] private Key debugRequestKey = Key.F9;

    [Header("Patient Symptoms")]
    [SerializeField]
    private List<WeightedItem<SymptomData>> possibleSymptoms = new();

    [SerializeField] private bool automaticRequestsEnabled = true;

    [Header("Tutorial")]
    [Tooltip("Symptom used by the tutorial. Tutorial requests have no deadline.")]
    [SerializeField] private SymptomData tutorialSymptom;

    [Header("Request Timer")]
    [SerializeField, Min(0.1f)]
    private float minRequestInterval = 5f;

    [SerializeField, Min(0.1f)]
    private float maxRequestInterval = 15f;

    [Header("Request Deadline")]
    [Tooltip("Seconds the nurse has to treat a request before it expires.")]
    [SerializeField, Min(1f)]
    private float requestDuration = 90f;

    [Tooltip("Shift Penalty added (percent of the full bar) when a request expires.")]
    [SerializeField, Min(0f)]
    private float expiryPenalty = 10f;

    [Tooltip("Shift Penalty added (percent of the full bar) when the nurse gives an item that doesn't treat " +
             "the symptom. Empty-handed attempts never cost anything. 0 = wrong items are only rejected.")]
    [SerializeField, Min(0f)]
    private float wrongTreatmentPenalty = 0f;

    [Tooltip("Optional. Built-in thresholds are used when empty.")]
    [SerializeField] private UrgencySettings urgencySettings;

    [Tooltip("Leave empty to use the PlayerStats found in the scene.")]
    [SerializeField] private PlayerStats playerStats;

    [Tooltip("Leave empty to register with the PatientRequestTracker found in the scene.")]
    [SerializeField] private PatientRequestTracker requestTracker;

    [Header("Events")]
    // Initialised so patients spawned with AddComponent (not deserialised) are safe to listen to.
    public UnityEvent onRequestCreated = new UnityEvent();
    public UnityEvent onRequestFulfilled = new UnityEvent();
    public UnityEvent onRequestExpired = new UnityEvent();

    // Code-facing events for UI and systems (C# events avoid Inspector wiring per patient).
    public event Action<BasePatient> RequestCreated;
    public event Action<BasePatient, UrgencyLevel> UrgencyChanged;
    public event Action<BasePatient> RequestResolved;
    public event Action<BasePatient> RequestExpired;
    /// <summary>Raised when the nurse tries to treat with an item (or nothing) that doesn't help.</summary>
    public event Action<BasePatient, ItemData> TreatmentRejected;

    public SymptomData CurrentSymptom { get; private set; }
    public bool HasActiveRequest => CurrentSymptom != null;
    public bool AutomaticRequestsEnabled => automaticRequestsEnabled;

    public string PatientName => string.IsNullOrEmpty(patientName) ? name : patientName;
    public string RoomName => !string.IsNullOrEmpty(roomName) ? roomName
        : transform.parent != null ? transform.parent.name : "";

    /// <summary>False for tutorial requests, which never expire.</summary>
    public bool HasDeadline { get; private set; }
    public float RequestDuration => requestDuration;
    public float ExpiryPenalty => expiryPenalty;
    public float WrongTreatmentPenalty => wrongTreatmentPenalty;
    public float RemainingTime { get; private set; }
    public float RemainingFraction => HasDeadline && requestDuration > 0f ? Mathf.Clamp01(RemainingTime / requestDuration) : 1f;
    public UrgencyLevel Urgency { get; private set; }
    public UrgencySettings UrgencySettings => urgencySettings;

    private float requestTimer;
    private readonly List<float> baseWeights = new();

    private void Awake()
    {
        // Live-ops multipliers are applied to these, so repeated config loads never compound.
        baseWeights.Clear();
        foreach (WeightedItem<SymptomData> entry in possibleSymptoms)
            baseWeights.Add(entry != null ? entry.weight : 0f);

        // Patients created after the tracker (spawned, additive rooms) still appear in the monitor.
        // Awake runs even if this component starts disabled.
        if (requestTracker == null)
            requestTracker = FindAnyObjectByType<PatientRequestTracker>();

        if (requestTracker != null)
            requestTracker.Register(this);
    }

    private void Start()
    {
        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        if (LiveOpsConfigManager.Instance != null)
        {
            LiveOpsConfigManager.Instance.OnConfigLoaded +=
                UpdateRequestsWeightsMultipiers;

            if (LiveOpsConfigManager.Instance.CurrentConfig != null)
            {
                UpdateRequestsWeightsMultipiers(
                    LiveOpsConfigManager.Instance.CurrentConfig
                );
            }
        }

        ResetRequestTimer();
    }

    private void OnDestroy()
    {
        if (requestTracker != null)
            requestTracker.Unregister(this);

        if (LiveOpsConfigManager.Instance != null)
        {
            LiveOpsConfigManager.Instance.OnConfigLoaded -=
                UpdateRequestsWeightsMultipiers;
        }
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (automaticRequestsEnabled &&
            Keyboard.current != null &&
            Keyboard.current[debugRequestKey].wasPressedThisFrame)
        {
            DebugGenerateRequest();
        }
#endif

        Tick(Time.deltaTime);
    }

    /// <summary>Advances request deadline and the time until the next request.</summary>
    internal void Tick(float deltaTime)
    {
        if (HasActiveRequest)
        {
            if (!HasDeadline)
                return;

            RemainingTime -= deltaTime;

            if (RemainingTime <= 0f)
            {
                Expire();
                return;
            }

            UpdateUrgency();
            return;
        }

        // Automatic requests pause while the tutorial controls this patient.
        if (!automaticRequestsEnabled)
            return;

        requestTimer -= deltaTime;

        if (requestTimer <= 0f)
            GenerateRequest();
    }

    // Generates a random request during normal gameplay.
    private void GenerateRequest()
    {
        if (HasActiveRequest)
            return;

        // The level may limit how many patients need the nurse at once: ask again later.
        if (requestTracker != null && !requestTracker.HasFreeRequestSlot)
        {
            ResetRequestTimer();
            return;
        }

        if (possibleSymptoms.Count == 0)
        {
            Debug.LogWarning(
                $"{gameObject.name} has no possible symptoms!"
            );

            ResetRequestTimer();
            return;
        }

        SymptomData selected =
            WeightedRandom.Choose<SymptomData>(possibleSymptoms);

        if (selected == null)
        {
            ResetRequestTimer();
            return;
        }

        CreateRequest(selected, true);
    }

    // Shared request creation logic.
    private bool CreateRequest(SymptomData symptom, bool withDeadline)
    {
        if (HasActiveRequest || symptom == null)
            return false;

        CurrentSymptom = symptom;
        HasDeadline = withDeadline;
        RemainingTime = requestDuration;
        Urgency = UrgencySettings.Evaluate(urgencySettings, RemainingFraction);

        Debug.Log(
            $"{PatientName} has {CurrentSymptom.DisplayName}"
        );

        onRequestCreated?.Invoke();
        RequestCreated?.Invoke(this);

        return true;
    }

    private void UpdateUrgency()
    {
        UrgencyLevel level = UrgencySettings.Evaluate(urgencySettings, RemainingFraction);

        if (level == Urgency)
            return;

        Urgency = level;
        UrgencyChanged?.Invoke(this, level);
    }

    // Generates the tutorial request assigned in the Inspector.
    public void GenerateTutorialRequest()
    {
        if (tutorialSymptom == null)
        {
            Debug.LogWarning(
                $"{gameObject.name} has no tutorial symptom!"
            );

            return;
        }

        if (HasActiveRequest)
        {
            Debug.LogWarning(
                $"{gameObject.name} already has an active request!"
            );

            return;
        }

        CreateRequest(tutorialSymptom, false);
    }

    /// <summary>Starts a request for a specific symptom (e.g. scripted events).</summary>
    public bool GenerateSpecificRequest(SymptomData symptom, bool withDeadline = true)
    {
        if (HasActiveRequest)
        {
            Debug.LogWarning(
                $"{gameObject.name} already has an active request!"
            );

            return false;
        }

        return CreateRequest(symptom, withDeadline);
    }

    /// <summary>
    /// Resolves the request if the item treats the current symptom. A wrong item leaves the request
    /// active and costs wrongTreatmentPenalty (if any); empty hands only leave it active.
    /// </summary>
    public bool TryTreat(ItemData deliveredItem)
    {
        if (!HasActiveRequest)
            return false;

        if (CurrentSymptom.IsTreatedBy(deliveredItem))
        {
            
        }
        else
        {
            if (deliveredItem != null && playerStats != null)
                playerStats.ApplyDismissalPenalty(wrongTreatmentPenalty, PenaltyCause.WrongTreatment);

            TreatmentRejected?.Invoke(this, deliveredItem);
            return false;
        }

        Debug.Log(
            $"{PatientName} treated for {CurrentSymptom.DisplayName} with {deliveredItem.itemName}"
        );

        CurrentSymptom = null;

        onRequestFulfilled?.Invoke();
        RequestResolved?.Invoke(this);

        ResetRequestTimer();

        // Notify the tutorial system.
        TutorialEvents.RaiseRequestFulfilled();

        return true;
    }

    private void Expire()
    {
        Debug.Log(
            $"{PatientName}'s request for {CurrentSymptom.DisplayName} expired."
        );

        CurrentSymptom = null;
        RemainingTime = 0f;

        if (playerStats != null)
            playerStats.ApplyDismissalPenalty(expiryPenalty, PenaltyCause.ExpiredRequest);

        onRequestExpired?.Invoke();
        RequestExpired?.Invoke(this);

        ResetRequestTimer();
    }

    private void ResetRequestTimer()
    {
        float min = Mathf.Max(0.1f, minRequestInterval);
        float max = Mathf.Max(min, maxRequestInterval);

        requestTimer = UnityEngine.Random.Range(min, max);
    }

    private void OnValidate()
    {
        minRequestInterval = Mathf.Max(0.1f, minRequestInterval);

        maxRequestInterval = Mathf.Max(
            minRequestInterval,
            maxRequestInterval
        );
    }

    public void DebugGenerateRequest()
    {
        if (!automaticRequestsEnabled)
            return;

        if (HasActiveRequest)
        {
            Debug.Log(
                $"{PatientName} already has a request: " +
                CurrentSymptom.DisplayName
            );

            return;
        }

        Debug.Log(
            $"{PatientName}: Debug request triggered!"
        );

        GenerateRequest();
    }

    /// <summary>
    /// Applies live-ops multipliers keyed by symptom id (config field "itemsRequestsMultiplier").
    /// Weights are recomputed from their base values, so reloading a config never compounds.
    /// </summary>
    public void UpdateRequestsWeightsMultipiers(LiveConfigData data)
    {
        Dictionary<string, float> multipliers =
            data?.activeEvent?.modifiers?.itemsRequestsMultiplier;

        for (int i = 0; i < possibleSymptoms.Count && i < baseWeights.Count; i++)
        {
            WeightedItem<SymptomData> entry = possibleSymptoms[i];

            if (entry == null || entry.item == null)
                continue;

            float multiplier = 1f;

            if (multipliers != null &&
                multipliers.TryGetValue(entry.item.Id, out float configured))
            {
                multiplier = configured;

                Debug.Log(
                    $"{entry.item.Id} request weight multiplied by {multiplier}"
                );
            }

            entry.weight = baseWeights[i] * multiplier;
        }
    }

    public void EnableAutomaticRequests()
    {
        automaticRequestsEnabled = true;

        ResetRequestTimer();
    }

    public void DisableAutomaticRequests()
    {
        automaticRequestsEnabled = false;
    }
}
