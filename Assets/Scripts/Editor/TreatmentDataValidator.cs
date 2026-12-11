using UnityEditor;
using UnityEngine;

/// <summary>Menu: Tools > Last Shift > Validate Treatment Data. Checks every TreatmentCatalog in the project.</summary>
public static class TreatmentDataValidator
{
    [MenuItem("Tools/Last Shift/Validate Treatment Data")]
    public static void ValidateAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:TreatmentCatalog");

        if (guids.Length == 0)
        {
            Debug.LogWarning("No TreatmentCatalog assets found.");
            return;
        }

        int problems = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>(path);

            foreach (string issue in catalog.Validate())
            {
                problems++;
                Debug.LogWarning($"[Treatment data] {path}: {issue}", catalog);
            }
        }

        if (problems == 0)
            Debug.Log($"[Treatment data] {guids.Length} catalog(s) valid.");
    }
}
