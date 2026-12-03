using System;
using UnityEngine;

/// <summary>One physical medicine item. Create a separate instance for each item you add to a list.</summary>
[Serializable]
public class Medicine
{
    public string displayName;
    [TextArea] public string description;

    public Medicine() { }
    public Medicine(string displayName, string description = "")
    {
        this.displayName = displayName;
        this.description = description;
    }
}

public enum RoomStatus { None, Normal, Warning, Critical }

[Serializable]
public class RoomEntry
{
    public string roomName;
    public RoomStatus status;
    public Medicine medicine; // optional - when set, the row shows the medicine instead of the status icon

    public RoomEntry() { }
    public RoomEntry(string roomName, RoomStatus status, Medicine medicine = null)
    {
        this.roomName = roomName;
        this.status = status;
        this.medicine = medicine;
    }
}
