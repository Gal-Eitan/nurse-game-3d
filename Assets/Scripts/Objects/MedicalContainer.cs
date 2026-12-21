using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cabinet / supply station. Interacting ([E]) opens the MedicalContainerUI listing its stock.
/// Stock is unlimited; each container can offer a different set (e.g. fewer items on Easy).
/// Putting an item back simply returns it to that unlimited stock.
/// Subclasses can keep a finite set of items instead (see MedicalCart) by overriding the stock methods.
/// 3D port of the 2D MedicalContainer.
/// </summary>
public class MedicalContainer : MonoBehaviour
{
    [Header("Available Items")]
    [SerializeField] private string containerName = "Medical Supplies";

    [SerializeField]
    private List<MedicalItemData> availableItems = new();

    [Header("UI")]
    [Tooltip("Leave empty to use the MedicalContainerUI found in the scene.")]
    [SerializeField] private MedicalContainerUI containerUI;

    [SerializeField] private NurseInteractable interactable;


    public string ContainerName => containerName;

    /// <summary>The items listed in the menu right now.</summary>
    public virtual IReadOnlyList<MedicalItemData> AvailableItems => availableItems;

    /// <summary>The items set in the Inspector (a cabinet's stock; a cart's starting contents).</summary>
    protected IReadOnlyList<MedicalItemData> ConfiguredItems => availableItems;

    /// <summary>Label of the menu's button that empties the nurse's hands into this container.</summary>
    public virtual string PutBackLabel => "Put back";

    /// <summary>What the menu tells the player after the item went in.</summary>
    public virtual string StoredMessage(ItemData item) => $"Put back the {item.itemName}.";

    /// <summary>Raised when the listed items change (never for a cabinet, whose stock is unlimited).</summary>
    public event Action<MedicalContainer> ContentsChanged;

    protected void RaiseContentsChanged() => ContentsChanged?.Invoke(this);

    /// <summary>
    /// The nurse takes one of the listed items. False if it isn't available here.
    /// A cabinet's stock is unlimited, so taking never uses it up.
    /// </summary>
    public virtual bool TryRemove(MedicalItemData item) => item != null && availableItems.Contains(item);

    /// <summary>
    /// The nurse puts the held item in. False (with a reason for the player) if it can't go in.
    /// A cabinet accepts anything: the item goes back to its unlimited stock.
    /// </summary>
    public virtual bool TryStore(ItemData item, out string refusal)
    {
        refusal = null;
        return item != null;
    }

    /// <summary>
    /// Replaces this cabinet's stock with the level's fixed inventory. Called once at level start by
    /// PatientRoster (via CabinetInventoryInitializer), before patients can be treated.
    /// </summary>
    public void InitializeStock(IEnumerable<MedicalItemData> items)
    {
        availableItems = new List<MedicalItemData>(items);
        RaiseContentsChanged();
    }

    protected virtual void Awake()
    {
        if (interactable == null)
            interactable = GetComponentInChildren<NurseInteractable>();
    }

    private void OnEnable()
    {
        if (interactable == null)
            return;

        interactable.onInteractBy.AddListener(Interact);
        interactable.prompt = "Open " + containerName;
    }

    private void OnDisable()
    {
        if (interactable != null)
            interactable.onInteractBy.RemoveListener(Interact);
    }

    public void Interact(GameObject nurse)
    {
        if (nurse == null)
            return;

        if (containerUI == null)
            containerUI = FindAnyObjectByType<MedicalContainerUI>(FindObjectsInactive.Include);

        if (containerUI == null)
        {
            Debug.LogWarning($"{name}: no MedicalContainerUI in the scene.", this);
            return;
        }
        ShiftSession.nonNPCInteractions.IncrementWentToCloset();
        containerUI.Open(this, nurse.GetComponentInParent<NurseItemCarrier>());
    }
}
