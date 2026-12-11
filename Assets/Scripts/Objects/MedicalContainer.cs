
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cabinet / supply station. Interacting ([E]) opens the MedicalContainerUI listing its stock.
/// Stock is unlimited; each container can offer a different set (e.g. fewer items on Easy).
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
    public IReadOnlyList<MedicalItemData> AvailableItems => availableItems;

    private void Awake()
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

        containerUI.Open(this, nurse.GetComponentInParent<NurseItemCarrier>());
    }
}
