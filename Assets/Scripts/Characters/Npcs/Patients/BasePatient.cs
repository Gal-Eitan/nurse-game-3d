using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>What happened when the nurse used E on a patient with an open request.</summary>
public enum TreatmentOutcome
{
    /// <summary>No open request (or the patient has died): nothing happened.</summary>
    NoRequest,
    /// <summary>Empty hands: the nurse checked the symptom and its severity.</summary>
    Inspected,
    /// <summary>The medication treats the symptom: the request is resolved.</summary>
    Treated,
    /// <summary>Wrong medication; the patient survived and still has the same symptom.</summary>
    WrongSurvived,
    /// <summary>Wrong medication; the patient died.</summary>
    Died,
    /// <summary>The item was handed to whoever simulates this patient (PatientTreatmentReceiver.Relay); the result comes later.</summary>
    Relayed
}

/// <summary>
/// A patient that periodically presents a symptom. The nurse must deliver a medication that
/// treats the symptom (per the level's TreatmentRegistry) before the request deadline runs out.
/// Expired requests move the nurse closer to dismissal (PlayerStats.ApplyDismissalPenalty).
/// PatientRoster admits each patient at level start: name and symptoms from the level's JSON,
/// the treatment rules and the treatment outcomes from its GameConfigSO.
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
    [Tooltip("Seconds the nurse has to treat a request before it expires, before the severity multiplier (TreatmentOutcomeSettings).")]
    [SerializeField, Min(1f)]
    private float requestDuration = 90f;

    [Tooltip("Shift Penalty added (percent of the full bar) when a request expires.")]
    [SerializeField, Min(0f)]
    private float expiryPenalty = 10f;

    [Tooltip("Bonus and penalties for treatments, and the chance a wrong one kills the patient. " +
             "Replaced by the level's GameConfigSO when PatientRoster admits the patient.")]
    [SerializeField]
    private TreatmentOutcomeSettings outcomes = TreatmentOutcomeSettings.None();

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
    /// <summary>Raised when the nurse delivers a medication that doesn't treat the symptom (before any death).</summary>
    public event Action<BasePatient, ItemData> TreatmentRejected;
    /// <summary>Raised when the nurse checks the patient empty-handed: the symptom and severity are shown.</summary>
    public event Action<BasePatient> Inspected;
    /// <summary>Raised after a wrong medication the patient survived; the request is still open.</summary>
    public event Action<BasePatient, ItemData> WrongTreatmentSurvived;
    /// <summary>Raised when a wrong medication kills the patient. The request ends and the patient makes no more.</summary>
    public event Action<BasePatient> Died;

    public SymptomData CurrentSymptom { get; private set; }
    public bool HasActiveRequest => CurrentSymptom != null;

    /// <summary>Severity (1-3) of the open request's symptom for this patient; 0 with no request.</summary>
    public int CurrentSeverity { get; private set; }
    public bool IsDeceased { get; private set; }
    public bool IsAdmitted { get; private set; }
    public string DiseaseName { get; private set; } = "";
    public TreatmentRegistry TreatmentRules => treatmentRules;
    public bool AutomaticRequestsEnabled => automaticRequestsEnabled;

    public string PatientName => string.IsNullOrEmpty(patientName) ? name : patientName;
    public string RoomName => !string.IsNullOrEmpty(roomName) ? roomName
        : transform.parent != null ? transform.parent.name : "";

    /// <summary>False for tutorial requests, which never expire.</summary>
    public bool HasDeadline { get; private set; }
    /// <summary>The base request time; each request's time is this times its severity's multiplier.</summary>
    public float RequestDuration => requestDuration;
    /// <summary>Seconds the open request had when it was made (RequestDuration scaled by its severity).</summary>
    public float CurrentRequestDuration { get; private set; }
    public float ExpiryPenalty => expiryPenalty;
    public float WrongTreatmentPenalty => outcomes.wrongTreatmentSurvivalPenalty;
    public TreatmentOutcomeSettings Outcomes => outcomes;
    public float RemainingTime { get; private set; }
    public float RemainingFraction => HasDeadline && CurrentRequestDuration > 0f ? Mathf.Clamp01(RemainingTime / CurrentRequestDuration) : 1f;
    public UrgencyLevel Urgency { get; private set; }
    public UrgencySettings UrgencySettings => urgencySettings;

    private float requestTimer;
    private readonly List<float> baseWeights = new();
    private readonly Dictionary<SymptomData, int> severities = new();
    private TreatmentRegistry treatmentRules;

    private void Awake()
    {
        RecordBaseWeights();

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

        // Patients added after the level started (not seen by the roster's Awake) are admitted here.
        if (!IsAdmitted)
        {
            PatientRoster roster = FindAnyObjectByType<PatientRoster>();
            if (roster != null)
                roster.Admit(this);
        }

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

    /// <summary>
    /// Gives the patient its treatment rules and outcome settings and, if a profile is given, its name and
    /// possible symptoms (each with weight 1) from the level's JSON. Called by PatientRoster once per level.
    /// A null profile keeps the authored name and symptom pool.
    /// </summary>
    public void Admit(PatientProfile profile, TreatmentRegistry rules, TreatmentOutcomeSettings outcomeSettings)
    {
        treatmentRules = rules;
        outcomes = outcomeSettings != null ? outcomeSettings.Clone() : TreatmentOutcomeSettings.None();
        severities.Clear();

        if (profile != null)
        {
            patientName = profile.PatientName;
            DiseaseName = profile.DiseaseName;
            possibleSymptoms = new List<WeightedItem<SymptomData>>();

            foreach (PatientSymptom possible in profile.PossibleSymptoms)
            {
                possibleSymptoms.Add(new WeightedItem<SymptomData> { item = possible.Symptom, weight = 1f });
                severities[possible.Symptom] = possible.Severity;
            }

            RecordBaseWeights();
        }

        IsAdmitted = true;
    }

    /// <summary>Severity (1-3) of a symptom for this patient. Symptoms outside its JSON entry count as 1.</summary>
    public int SeverityOf(SymptomData symptom) =>
        symptom != null && severities.TryGetValue(symptom, out int severity) ? severity : 1;

    /// <summary>True when the item treats the current symptom under the level's treatment rules.</summary>
    public bool CanBeTreatedBy(ItemData item) =>
        HasActiveRequest && treatmentRules != null && treatmentRules.CanTreat(item, CurrentSymptom);

    // Live-ops multipliers are applied to these, so repeated config loads never compound.
    private void RecordBaseWeights()
    {
        baseWeights.Clear();
        foreach (WeightedItem<SymptomData> entry in possibleSymptoms)
            baseWeights.Add(entry != null ? entry.weight : 0f);
    }

    /// <summary>Advances request deadline and the time until the next request.</summary>
    internal void Tick(float deltaTime)
    {
        if (IsMirror)
        {
            // Another game instance owns this patient: count down for display only, never expire or request.
            if (HasActiveRequest && HasDeadline)
            {
                RemainingTime = Mathf.Max(0f, RemainingTime - deltaTime);
                UpdateUrgency();
            }
            return;
        }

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

        // Automatic requests pause while the tutorial controls this patient; the dead make none.
        if (!automaticRequestsEnabled || IsDeceased)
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
        if (HasActiveRequest || symptom == null || IsDeceased)
            return false;

        CurrentSymptom = symptom;
        CurrentSeverity = SeverityOf(symptom);
        HasDeadline = withDeadline;
        // More severe symptoms give the nurse less time, so they turn Urgent and Critical sooner.
        CurrentRequestDuration = requestDuration * outcomes.TimeMultiplier(CurrentSeverity);
        RemainingTime = CurrentRequestDuration;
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
    /// The nurse uses E on the patient. Empty hands: the symptom is inspected. The right medication
    /// resolves the request (plus the configured bonus). A wrong one may kill the patient (chance by the
    /// symptom's severity: death penalty) or not (survival penalty, same symptom stays). Exactly one
    /// bonus or penalty per delivery. Consuming the held item is the caller's job (PatientTreatmentReceiver).
    /// </summary>
    public TreatmentOutcome Deliver(ItemData deliveredItem)
    {
        if (!HasActiveRequest || IsDeceased)
            return TreatmentOutcome.NoRequest;

        if (deliveredItem == null)
        {
            Inspected?.Invoke(this);
            return TreatmentOutcome.Inspected;
        }

        // A mirror only shows the patient; deliveries go to its owner (PatientTreatmentReceiver.Relay).
        if (IsMirror)
            return TreatmentOutcome.NoRequest;

        if (CanBeTreatedBy(deliveredItem))
        {
            Resolve(deliveredItem);
            return TreatmentOutcome.Treated;
        }

        TreatmentRejected?.Invoke(this, deliveredItem);

        if (RollDeath(outcomes.DeathChance(CurrentSeverity)))
        {
            Die();
            return TreatmentOutcome.Died;
        }

        if (playerStats != null)
            playerStats.ApplyDismissalPenalty(outcomes.wrongTreatmentSurvivalPenalty, PenaltyCause.WrongTreatment);

        WrongTreatmentSurvived?.Invoke(this, deliveredItem);
        return TreatmentOutcome.WrongSurvived;
    }

    /// <summary>Delivers the item; true only if it treated the symptom (see Deliver).</summary>
    public bool TryTreat(ItemData deliveredItem) => Deliver(deliveredItem) == TreatmentOutcome.Treated;

    private static bool RollDeath(float chance) =>
        chance >= 1f || (chance > 0f && UnityEngine.Random.value < chance);

    private void Resolve(ItemData deliveredItem)
    {
        Debug.Log(
            $"{PatientName} treated for {CurrentSymptom.DisplayName} with {deliveredItem.itemName}"
        );

        CurrentSymptom = null;
        CurrentSeverity = 0;

        if (playerStats != null)
            playerStats.ReduceShiftPenalty(outcomes.correctTreatmentBonus);

        onRequestFulfilled?.Invoke();
        RequestResolved?.Invoke(this);

        ResetRequestTimer();

        // Notify the tutorial system.
        TutorialEvents.RaiseRequestFulfilled();
    }

    private void Die()
    {
        Debug.Log($"{PatientName} died after a wrong treatment for {CurrentSymptom.DisplayName}.");

        // The patient leaves play: no more requests, and nobody takes the bed.
        IsDeceased = true;
        CurrentSymptom = null;
        CurrentSeverity = 0;
        RemainingTime = 0f;

        if (playerStats != null)
            playerStats.ApplyDismissalPenalty(outcomes.patientDeathPenalty, PenaltyCause.PatientDied);

        Died?.Invoke(this);
    }

    private void Expire()
    {
        Debug.Log(
            $"{PatientName}'s request for {CurrentSymptom.DisplayName} expired."
        );

        CurrentSymptom = null;
        CurrentSeverity = 0;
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

    // ---------------------------------------------------------------- mirror (state owned elsewhere)

    /// <summary>
    /// True while another game instance simulates this patient (e.g. the other player in co-op). A mirror
    /// makes no requests, never expires one and applies no penalties; its state comes from MirrorRequest,
    /// MirrorRequestEnded and MirrorRejected, which raise the usual events so the HUD keeps working.
    /// </summary>
    public bool IsMirror { get; private set; }

    /// <summary>Turns mirroring on or off. Turning it on drops any request this copy made on its own.</summary>
    public void SetMirror(bool mirror)
    {
        if (mirror && !IsMirror && HasActiveRequest)
        {
            CurrentSymptom = null;
            CurrentSeverity = 0;
            RemainingTime = 0f;
            RequestResolved?.Invoke(this);
        }

        IsMirror = mirror;
    }

    /// <summary>One of this patient's possible symptoms by SymptomData.Id (ignoring case), or null.</summary>
    public SymptomData FindPossibleSymptom(string symptomId)
    {
        if (string.IsNullOrEmpty(symptomId))
            return null;

        foreach (WeightedItem<SymptomData> entry in possibleSymptoms)
            if (entry != null && entry.item != null &&
                string.Equals(entry.item.Id, symptomId, StringComparison.OrdinalIgnoreCase))
                return entry.item;
        return null;
    }

    /// <summary>Mirror: shows this request (starting it if it isn't the current one) with this much time left.</summary>
    public void MirrorRequest(SymptomData symptom, float remainingTime)
    {
        if (!IsMirror || symptom == null || IsDeceased)
            return;

        if (!HasActiveRequest || CurrentSymptom != symptom)
        {
            if (HasActiveRequest)
                MirrorRequestEnded(RequestEndReason.Removed);
            CreateRequest(symptom, true);
        }

        RemainingTime = Mathf.Clamp(remainingTime, 0f, CurrentRequestDuration);
        UpdateUrgency();
    }

    /// <summary>Mirror: the owner's request ended (treated, expired or the patient died). No penalties here.</summary>
    public void MirrorRequestEnded(RequestEndReason reason)
    {
        if (!IsMirror)
            return;

        if (reason == RequestEndReason.Died)
        {
            if (IsDeceased)
                return;
            IsDeceased = true;
            CurrentSymptom = null;
            CurrentSeverity = 0;
            RemainingTime = 0f;
            Died?.Invoke(this);
            return;
        }

        if (!HasActiveRequest)
            return;

        CurrentSymptom = null;
        CurrentSeverity = 0;
        RemainingTime = 0f;

        if (reason == RequestEndReason.Expired)
        {
            onRequestExpired?.Invoke();
            RequestExpired?.Invoke(this);
        }
        else
        {
            if (reason == RequestEndReason.Treated)
                onRequestFulfilled?.Invoke();
            RequestResolved?.Invoke(this);
        }
    }

    /// <summary>Mirror: the owner rejected a delivered item; survived means the same symptom stays.</summary>
    public void MirrorRejected(ItemData item, bool survived)
    {
        if (!IsMirror || item == null)
            return;

        TreatmentRejected?.Invoke(this, item);
        if (survived)
            WrongTreatmentSurvived?.Invoke(this, item);
    }
}
