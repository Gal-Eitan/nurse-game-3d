using System.Collections.Generic;

/// <summary>A symptom a patient can present with, resolved to its asset, with that patient's severity.</summary>
public readonly struct PatientSymptom
{
    public readonly SymptomData Symptom;
    public readonly int Severity;

    public PatientSymptom(SymptomData symptom, int severity)
    {
        Symptom = symptom;
        Severity = severity;
    }
}

/// <summary>One patient entry of the level's JSON, resolved to assets. Read-only at runtime.</summary>
public sealed class PatientProfile
{
    public string PatientName { get; }
    public string DiseaseName { get; }
    public IReadOnlyList<PatientSymptom> PossibleSymptoms { get; }

    public PatientProfile(string patientName, string diseaseName, IReadOnlyList<PatientSymptom> possibleSymptoms)
    {
        PatientName = patientName;
        DiseaseName = diseaseName;
        PossibleSymptoms = possibleSymptoms;
    }

    public static string SeverityLabel(int severity)
    {
        switch (severity)
        {
            case 1: return "Mild";
            case 2: return "Moderate";
            case 3: return "Severe";
            default: return "Unknown";
        }
    }
}
