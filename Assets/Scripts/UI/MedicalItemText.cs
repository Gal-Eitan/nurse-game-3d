using System.Text;

/// <summary>Player-facing text built from medical item data (no hard-coded treatments).</summary>
public static class MedicalItemText
{
    public const string TreatsPrefix = "Treats: ";

    /// <summary>"Treats: Headache, Fever" from MedicalItemData.TreatedSymptoms.</summary>
    public static string TreatsLine(MedicalItemData item)
    {
        var sb = new StringBuilder(TreatsPrefix);
        bool any = false;

        if (item != null)
        {
            foreach (SymptomData symptom in item.TreatedSymptoms)
            {
                if (symptom == null)
                    continue;

                if (any)
                    sb.Append(", ");

                sb.Append(symptom.DisplayName);
                any = true;
            }
        }

        if (!any)
            sb.Append("nothing");

        return sb.ToString();
    }
}
