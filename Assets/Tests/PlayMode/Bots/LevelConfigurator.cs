using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Test-side setup of one experiment run: writes an ExperimentConfig into the level's existing
/// serialized gameplay fields (as a designer would in the Inspector) and sets the number of patients.
/// Fewer patients: the extra beds are switched off. More: an existing patient's bed is copied into
/// empty rooms (valid placements per level below). Gameplay code has no knowledge of this.
/// </summary>
public static class LevelConfigurator
{
    /// <summary>Beds for empty rooms, as (x, z, yaw) in the level model's file space (see LevelBuildKit.P).</summary>
    public static readonly Dictionary<string, (float x, float z, float yaw)[]> ExtraBedSlots = new()
    {
        ["Easy"] = new[] { (1.15f, 3.2f, -90f), (21.85f, 3.2f, 90f) },
        ["Medium"] = new[] { (1.15f, 6.0f, -90f), (22.7f, 3.5f, 90f) },
        ["Hard"] = new[] { (3.6f, 1.15f, 180f), (9.6f, 1.15f, 180f), (20.4f, 1.15f, 180f) },
    };

    public static int MaxPatients(string level, int builtIn) =>
        builtIn + (ExtraBedSlots.TryGetValue(level, out var slots) ? slots.Length : 0);

    public static void Apply(string level, ExperimentConfig config)
    {
        var tracker = UnityEngine.Object.FindAnyObjectByType<PatientRequestTracker>();
        if (config.Patients.HasValue)
            SetPatientCount(level, tracker, config.Patients.Value);

        foreach (BasePatient p in tracker.Patients.Where(p => p != null && p.isActiveAndEnabled))
        {
            SetIf(p, "requestDuration", config.RequestDuration);
            SetIf(p, "expiryPenalty", config.ExpiryPenalty);
            if (config.WrongTreatmentPenalty.HasValue)
                p.Outcomes.wrongTreatmentSurvivalPenalty = config.WrongTreatmentPenalty.Value; // the patient's own copy
            SetIf(p, "minRequestInterval", config.MinRequestInterval);
            SetIf(p, "maxRequestInterval", config.MaxRequestInterval);
            p.EnableAutomaticRequests(); // restarts the request timer with the new interval
        }

        if (config.MaxSimultaneousRequests.HasValue)
            Set(tracker, "maxSimultaneousRequests", config.MaxSimultaneousRequests.Value);

        foreach (VendingMachine m in UnityEngine.Object.FindObjectsByType<VendingMachine>(FindObjectsSortMode.None))
            SetIf(m, "restoreAmount", m.RestoredStat == VendingMachine.StatType.Energy ? config.EnergyRestore : config.WakefulnessRestore);
    }

    private static void SetPatientCount(string level, PatientRequestTracker tracker, int count)
    {
        List<BasePatient> built = tracker.Patients.Where(p => p != null).OrderBy(p => p.RoomName).ToList();
        if (count < 1 || count > MaxPatients(level, built.Count))
            throw new ArgumentOutOfRangeException(nameof(count), $"{level} has room for 1..{MaxPatients(level, built.Count)} patients");

        for (int i = count; i < built.Count; i++)
            built[i].gameObject.SetActive(false); // no requests, not in the patient count

        (float x, float z, float yaw)[] slots = ExtraBedSlots.TryGetValue(level, out var s) ? s : Array.Empty<(float, float, float)>();
        for (int i = 0; i < count - built.Count; i++)
        {
            (float x, float z, float yaw) = slots[i];
            var room = new GameObject($"Extra Room {i + 1}");
            BasePatient copy = UnityEngine.Object.Instantiate(built[0], new Vector3(-x, 0f, z), Quaternion.Euler(0f, -yaw, 0f), room.transform);
            // Give the new bed its own JSON patient now (as the game would in its Start), so the settings below stick.
            UnityEngine.Object.FindAnyObjectByType<PatientRoster>()?.Admit(copy);
            Set(copy, "patientName", $"Extra Patient {i + 1}");
            Set(copy, "roomName", room.name);
            tracker.Register(copy); // Awake registers too; harmless if already there
        }
    }

    private static void SetIf<T>(object target, string field, T? value) where T : struct
    {
        if (value.HasValue) Set(target, field, value.Value);
    }

    private static void Set(object target, string field, object value)
    {
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null)
            throw new MissingFieldException(target.GetType().Name, field); // a renamed gameplay field: technical failure
        f.SetValue(target, value);
    }
}
