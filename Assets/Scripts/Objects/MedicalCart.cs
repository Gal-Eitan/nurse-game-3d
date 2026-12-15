using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A medical cart: a container that keeps what is put into it. Opening it ([E]) shows its contents in the
/// same MedicalContainerUI as a cabinet. Taking an item removes it from the cart, and the menu's
/// "Put in cart" button stores the item the nurse is holding, up to the cart's capacity.
/// The Inspector's item list is what the cart starts the shift with.
/// </summary>
public class MedicalCart : MedicalContainer
{
    [Header("Cart")]
    [Tooltip("How many items fit in the cart.")]
    [SerializeField, Min(1)] private int capacity = 6;

    private readonly List<MedicalItemData> contents = new();

    public int Capacity => capacity;
    public int Count => contents.Count;
    public bool IsFull => contents.Count >= capacity;

    public override IReadOnlyList<MedicalItemData> AvailableItems => contents;
    public override string PutBackLabel => "Put in cart";

    public override string StoredMessage(ItemData item) =>
        $"Put the {item.itemName} in the {ContainerName} ({contents.Count}/{capacity}).";

    protected override void Awake()
    {
        base.Awake();
        foreach (MedicalItemData item in ConfiguredItems)
        {
            if (item != null && !IsFull)
                contents.Add(item);
        }
    }

    public override bool TryRemove(MedicalItemData item)
    {
        if (item == null || !contents.Remove(item))
            return false;

        RaiseContentsChanged();
        return true;
    }

    public override bool TryStore(ItemData item, out string refusal)
    {
        if (item is not MedicalItemData medical)
        {
            refusal = item == null ? null : $"The {item.itemName} doesn't go in the cart.";
            return false;
        }

        if (IsFull)
        {
            refusal = $"The cart is full ({capacity} items).";
            return false;
        }

        contents.Add(medical);
        refusal = null;
        RaiseContentsChanged();
        return true;
    }
}
