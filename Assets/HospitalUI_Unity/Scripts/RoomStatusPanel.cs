using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Top-left panel ("Room status"). Add / remove rooms at runtime.</summary>
public class RoomStatusPanel : MonoBehaviour
{
    [SerializeField] private RectTransform content;
    [SerializeField] private RoomRow rowPrefab;

    private readonly List<RoomEntry> entries = new List<RoomEntry>();
    private readonly Dictionary<RoomEntry, RoomRow> rows = new Dictionary<RoomEntry, RoomRow>();

    public IReadOnlyList<RoomEntry> Entries => entries;
    public event Action ListChanged;

    public bool AddRoom(RoomEntry entry)
    {
        if (entry == null || rows.ContainsKey(entry)) return false;
        RoomRow row = Instantiate(rowPrefab, content);
        row.Setup(entry);
        rows.Add(entry, row);
        entries.Add(entry);
        ListChanged?.Invoke();
        return true;
    }

    public bool RemoveRoom(RoomEntry entry)
    {
        if (entry == null || !rows.TryGetValue(entry, out RoomRow row)) return false;
        Destroy(row.gameObject);
        rows.Remove(entry);
        entries.Remove(entry);
        ListChanged?.Invoke();
        return true;
    }

    /// <summary>Call after you change an entry's status / medicine to redraw its row.</summary>
    public void RefreshRoom(RoomEntry entry)
    {
        if (entry != null && rows.TryGetValue(entry, out RoomRow row)) row.Setup(entry);
    }

    public void Clear()
    {
        foreach (var row in rows.Values) Destroy(row.gameObject);
        rows.Clear();
        entries.Clear();
        ListChanged?.Invoke();
    }
}
