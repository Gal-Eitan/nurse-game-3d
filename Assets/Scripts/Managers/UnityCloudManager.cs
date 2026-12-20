using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using UnityEngine;

[Serializable]
public class LevelSavePayload
{
    public ShiftResult shiftResult;
    public NonNPCInteractionCounter nonNpcInteractions;
    public string savedAtUtc;
}

public static class UnityCloudManager
{
    public static async void SaveLevelResultToCloud(ShiftResult shiftResult, NonNPCInteractionCounter interactions)
    {
        if (shiftResult == null || interactions == null)
        {
            Debug.LogWarning("SaveLevelResultToCloud: ShiftResult or NonNPCInteractionCounter is null.");
            return;
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            Debug.LogWarning("Cannot save to cloud: no user is currently signed in.");
            return;
        }

        try
        {
            // 1. איחוד שני העצמים לאובייקט אחד
            LevelSavePayload payload = new LevelSavePayload
            {
                shiftResult = shiftResult,
                nonNpcInteractions = interactions,
                savedAtUtc = DateTime.UtcNow.ToString("o")
            };

            // 2. המרה ל-JSON עם StringEnumConverter כדי שה-enum יישמר כ-string
            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                Converters = new List<JsonConverter> { new StringEnumConverter() }
            };

            string json = JsonConvert.SerializeObject(payload, settings);
            byte[] fileBytes = Encoding.UTF8.GetBytes(json);

            // שם קובץ ייחודי לפי השלב והזמן
            string safeLevelName = string.IsNullOrEmpty(shiftResult.LevelScene)
                ? "unknown_level"
                : shiftResult.LevelScene.Replace(" ", "_");
            string fileName = $"{safeLevelName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";

            // 3. שמירת הקובץ ב-Unity Cloud Save תחת המשתמש שמחובר
            await CloudSaveService.Instance.Files.Player.SaveAsync(fileName, fileBytes);

            Debug.Log($"Level result saved to Cloud Save as file: {fileName}\n{json}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to save level result to cloud: {ex.Message}");
        }
    }
}
