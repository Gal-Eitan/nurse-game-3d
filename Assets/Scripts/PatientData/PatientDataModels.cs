using System;
using System.Collections.Generic;

// JSON shape of a level's patient file (read with JsonUtility, so field names match the JSON keys).
//
// {
//   "patients": [
//     { "patientName": "Mr. Cohen", "diseaseName": "Migraine",
//       "possibleSymptoms": [ { "symptomName": "Headache", "severity": 1, "treatments": [ "Paracetamol" ] } ] }
//   ]
// }
//
// symptomName matches a SymptomData id (or display name); treatments match MedicalItemData ids (or item names).

[Serializable]
public class PatientDataFile
{
    public List<PatientEntry> patients = new();
}

[Serializable]
public class PatientEntry
{
    public string patientName;
    public string diseaseName;
    public List<SymptomEntry> possibleSymptoms = new();
}

[Serializable]
public class SymptomEntry
{
    public string symptomName;

    /// <summary>1 (mild) to 3 (severe). Sets the chance that a wrong treatment kills the patient.</summary>
    public int severity;

    /// <summary>Every medication listed here treats the symptom.</summary>
    public List<string> treatments = new();
}
