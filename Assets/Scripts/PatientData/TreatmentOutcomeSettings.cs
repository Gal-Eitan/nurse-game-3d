using System;
using UnityEngine;

/// <summary>
/// What a delivered medication does to the Shift Penalty and to the patient. Values are percent of the
/// full Shift Penalty bar. A level's GameConfigSO holds the tuned values; PatientRoster gives each patient a copy.
/// </summary>
[Serializable]
public class TreatmentOutcomeSettings
{
    [Header("Wrong treatment: chance the patient dies, by symptom severity")]
    [Range(0f, 1f)] public float severity1DeathChance = 0.1f;
    [Range(0f, 1f)] public float severity2DeathChance = 0.45f;
    [Range(0f, 1f)] public float severity3DeathChance = 0.85f;

    [Header("Shift Penalty (percent of the full bar)")]
    [Tooltip("Taken off the Shift Penalty when the right medication is delivered.")]
    [Min(0f)] public float correctTreatmentBonus = 0f;

    [Tooltip("Added when a wrong medication is delivered and the patient survives.")]
    [Min(0f)] public float wrongTreatmentSurvivalPenalty = 0f;

    [Tooltip("Added when a wrong medication kills the patient.")]
    [Min(0f)] public float patientDeathPenalty = 10f;

    /// <summary>No deaths, no bonus, no penalties: what a patient does when no level config is assigned.</summary>
    public static TreatmentOutcomeSettings None() => new TreatmentOutcomeSettings
    {
        severity1DeathChance = 0f,
        severity2DeathChance = 0f,
        severity3DeathChance = 0f,
        correctTreatmentBonus = 0f,
        wrongTreatmentSurvivalPenalty = 0f,
        patientDeathPenalty = 0f,
    };

    public TreatmentOutcomeSettings Clone() => (TreatmentOutcomeSettings)MemberwiseClone();

    /// <summary>Death chance for a wrong treatment of a symptom with this severity (clamped to 1-3).</summary>
    public float DeathChance(int severity)
    {
        switch (Mathf.Clamp(severity, 1, 3))
        {
            case 1: return severity1DeathChance;
            case 2: return severity2DeathChance;
            default: return severity3DeathChance;
        }
    }
}
