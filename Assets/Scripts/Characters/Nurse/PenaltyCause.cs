/// <summary>Why the nurse was moved closer to dismissal (Shift Penalty).</summary>
public enum PenaltyCause
{
    /// <summary>A patient's request ran out of time.</summary>
    ExpiredRequest,

    /// <summary>The nurse gave a patient an item that doesn't treat their symptom.</summary>
    WrongTreatment,

    /// <summary>A wrong treatment killed the patient.</summary>
    PatientDied,

    /// <summary>Anything else (scripted events, designer tools).</summary>
    Other
}
