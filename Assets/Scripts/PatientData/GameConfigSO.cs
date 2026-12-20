using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One level's patient and treatment setup: the patient JSON, the medication/symptom assets it refers to,
/// the cabinet's extra distractor medications and the treatment outcomes. Each level scene's PatientRoster
/// points at its own asset, so levels differ by data only.
/// Request timing, deadlines and expiry penalties stay on the patients (set by the level builders).
/// </summary>
[CreateAssetMenu(fileName = "GameConfig", menuName = "Hospital/Game Config")]
public class GameConfigSO : ScriptableObject
{
    public const int MaxBaselineDistractors = 3;

    [Header("Patient data")]
    [Tooltip("JSON with the level's patients and, per symptom, its severity and every medication that treats it.")]
    [SerializeField] private TextAsset patientData;

    [Tooltip("The symptom and medication assets the JSON's names resolve to.")]
    [SerializeField] private TreatmentCatalog catalog;

    [Tooltip("Icon for a medication named in the JSON that has no asset (a runtime item is made for it).")]
    [SerializeField] private Sprite fallbackMedicationIcon;

    [Header("Patients")]
    [Tooltip("How many beds get a patient at the start. 0 = every bed. Never more than the beds or the JSON's patients.")]
    [SerializeField, Min(0)] private int initialPatientCount = 0;

    [Tooltip("Pick patients for the beds at random (without repeats). Off: the JSON order, beds sorted by room.")]
    [SerializeField] private bool randomizePatientAssignment = true;

    [Header("Medication cabinets")]
    [Tooltip("Up to three medications stocked from the start even though no symptom in the level needs them.")]
    [SerializeField] private List<MedicalItemData> baselineDistractors = new();

    [Header("Treatment outcomes")]
    [SerializeField] private TreatmentOutcomeSettings outcomes = new();

    public TextAsset PatientData => patientData;
    public TreatmentCatalog Catalog => catalog;
    public Sprite FallbackMedicationIcon => fallbackMedicationIcon;
    public int InitialPatientCount => initialPatientCount;
    public bool RandomizePatientAssignment => randomizePatientAssignment;
    public IReadOnlyList<MedicalItemData> BaselineDistractors => baselineDistractors;
    public TreatmentOutcomeSettings Outcomes => outcomes;

    private void OnValidate()
    {
        if (baselineDistractors.Count > MaxBaselineDistractors)
            Debug.LogWarning($"{name}: more than {MaxBaselineDistractors} baseline distractors.", this);
    }
}
