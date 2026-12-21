using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: Tools > Last Shift > Validate Treatment Data. Loads every GameConfigSO's patient JSON and reports
/// its data problems (severity range, missing treatments, unknown or duplicate medications, conflicting
/// definitions), and checks every TreatmentCatalog.
/// </summary>
public static class TreatmentDataValidator
{
    [MenuItem("Tools/Last Shift/Validate Treatment Data")]
    public static void ValidateAll()
    {
        int problems = 0, checkedAssets = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:TreatmentCatalog"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var catalog = AssetDatabase.LoadAssetAtPath<TreatmentCatalog>(path);
            checkedAssets++;

            foreach (string issue in catalog.Validate())
            {
                problems++;
                Debug.LogWarning($"[Treatment data] {path}: {issue}", catalog);
            }
        }

        foreach (string guid in AssetDatabase.FindAssets("t:GameConfigSO"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var config = AssetDatabase.LoadAssetAtPath<GameConfigSO>(path);
            checkedAssets++;

            LevelPatientData data = PatientDataLoader.Load(config);
            foreach (string issue in data.Errors)
            {
                problems++;
                Debug.LogWarning($"[Patient data] {path}: {issue}", config);
            }

            foreach (string issue in data.Warnings)
            {
                problems++;
                Debug.LogWarning($"[Patient data] {path}: {issue}", config);
            }

            data.ReleaseRuntimeAssets();
        }

        if (checkedAssets == 0)
            Debug.LogWarning("No TreatmentCatalog or GameConfigSO assets found.");
        else if (problems == 0)
            Debug.Log($"[Treatment data] {checkedAssets} asset(s) valid.");
    }
}
