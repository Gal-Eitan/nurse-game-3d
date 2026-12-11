using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD slot showing what the nurse is carrying. Updates only on NurseItemCarrier.HeldItemChanged.</summary>
public class HeldItemView : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Leave empty to use the NurseItemCarrier found in the scene.")]
    [SerializeField] private NurseItemCarrier carrier;

    [Header("References (wired by the prefab)")]
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text label;

    [SerializeField] private string emptyText = "Hands free";

    private bool started;

    public string ShownText => label != null ? label.text : null;

    private void OnEnable()
    {
        if (carrier == null)
            carrier = FindAnyObjectByType<NurseItemCarrier>();

        if (carrier != null)
            carrier.HeldItemChanged += Show;

        if (started)
            Show(carrier != null ? carrier.HeldItem : null);
    }

    private void Start()
    {
        started = true;
        Show(carrier != null ? carrier.HeldItem : null);
    }

    private void OnDisable()
    {
        if (carrier != null)
            carrier.HeldItemChanged -= Show;
    }

    private void Show(ItemData item)
    {
        if (label != null)
        {
            label.text = item != null ? item.itemName : emptyText;
            label.color = item != null ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        }

        if (icon != null)
        {
            icon.sprite = item != null ? item.icon : null;
            icon.enabled = item != null && item.icon != null;
        }
    }
}
