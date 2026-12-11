using System;
using UnityEngine;

/// <summary>
/// The item the nurse is carrying. Holds one item at a time, like the 2D game's ItemHolder.
/// Put on the nurse (NurseFPS). UI listens to HeldItemChanged.
/// </summary>
public class NurseItemCarrier : MonoBehaviour
{
    [SerializeField] private ItemData heldItem;

    public ItemData HeldItem => heldItem;
    public bool IsHolding => heldItem != null;

    public event Action<ItemData> HeldItemChanged;

    /// <summary>Picks up an item if the nurse's hands are free.</summary>
    public bool TryHold(ItemData item)
    {
        if (item == null || IsHolding)
            return false;

        heldItem = item;
        HeldItemChanged?.Invoke(heldItem);

        TutorialEvents.RaiseItemPickedUp(item);
        return true;
    }

    /// <summary>Removes and returns the held item (null when empty).</summary>
    public ItemData TakeHeldItem()
    {
        ItemData item = heldItem;

        if (item == null)
            return null;

        heldItem = null;
        HeldItemChanged?.Invoke(null);
        return item;
    }

    public void Clear() => TakeHeldItem();
}
