using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// One per level. At level start it loads the level's patient JSON once (GameConfigSO), builds the
/// treatment rules, stocks the cabinets with the fixed inventory, and gives each bed's patient a different
/// JSON patient (picked without repeats). Patients then stay in their beds for the whole shift.
/// Everything is rebuilt when the scene loads again, so restarting a level starts fresh.
/// </summary>
[DefaultExecutionOrder(-100)]
public class PatientRoster : MonoBehaviour
{
    [SerializeField] private GameConfigSO config;

    [Tooltip("Cabinet for medications that no cabinet lists in the scene. Leave empty for the first cabinet.")]
    [SerializeField] private MedicalContainer defaultCabinet;

    private readonly List<PatientProfile> unassigned = new();
    private readonly List<BasePatient> admitted = new();
    private LevelPatientData data;
    private int bedsToFill;

    public GameConfigSO Config => config;
    public TreatmentRegistry Registry => data?.Registry;
    public LevelPatientData Data => data;
    public bool IsInitialized => data != null;

    /// <summary>The fixed cabinet inventory chosen at level start.</summary>
    public IReadOnlyList<MedicalItemData> Inventory { get; private set; } = new List<MedicalItemData>();

    public IReadOnlyList<BasePatient> AdmittedPatients => admitted;

    /// <summary>JSON patients that haven't been given a bed (yet).</summary>
    public int UnassignedPatientCount => unassigned.Count;

    private void Awake()
    {
        Initialize();
    }

    private void OnDestroy()
    {
        data?.ReleaseRuntimeAssets();
    }

    /// <summary>Loads the data, stocks the cabinets and admits the scene's patients. Runs once.</summary>
    public void Initialize()
    {
        if (IsInitialized)
            return;

        data = PatientDataLoader.Load(config);
        foreach (string error in data.Errors)
            Debug.LogError($"[Patient data] {error}", this);
        foreach (string warning in data.Warnings)
            Debug.LogWarning($"[Patient data] {warning}", this);

        // Cabinets first, so every medication a patient could need is there before anyone can be treated.
        Inventory = CabinetInventoryInitializer.BuildInventory(
            data.Registry, data.Patients, config != null ? config.BaselineDistractors : null);
        CabinetInventoryInitializer.Populate(
            FindObjectsByType<MedicalContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            Inventory, defaultCabinet);

        unassigned.AddRange(data.Patients);
        if (config == null || config.RandomizePatientAssignment)
            Shuffle(unassigned);

        int requested = config != null ? config.InitialPatientCount : 0;
        bedsToFill = requested > 0 ? requested : int.MaxValue;

        IEnumerable<BasePatient> beds = FindObjectsByType<BasePatient>(FindObjectsSortMode.None)
            .OrderBy(p => p.RoomName, System.StringComparer.Ordinal)
            .ThenBy(p => p.name, System.StringComparer.Ordinal);
        foreach (BasePatient patient in beds)
            Admit(patient);
    }

    /// <summary>
    /// Gives a bed's patient the next unused JSON patient. If none is left (or the level's patient count
    /// is reached) the bed stays empty: its patient is switched off. Each JSON patient is used at most once.
    /// </summary>
    public void Admit(BasePatient patient)
    {
        if (patient == null || patient.IsAdmitted)
            return;

        Initialize();

        if (admitted.Count >= bedsToFill || unassigned.Count == 0)
        {
            Debug.LogWarning($"{patient.RoomName}: no patient left in the level's patient data; the bed stays empty.", patient);
            patient.Admit(null, data.Registry, Outcomes);
            patient.gameObject.SetActive(false);
            return;
        }

        PatientProfile profile = unassigned[0];
        unassigned.RemoveAt(0);
        patient.Admit(profile, data.Registry, Outcomes);
        admitted.Add(patient);
    }

    private TreatmentOutcomeSettings Outcomes => config != null ? config.Outcomes : TreatmentOutcomeSettings.None();

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
