
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One medical item in a container list: icon, name, description and the symptoms it treats.
/// Ported from the 2D game; text comes from MedicalItemData and the level's treatment rules,
/// so new items need no UI changes.
/// </summary>
public class MedicalItemButton : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image itemIcon;
    [SerializeField] private TextMeshProUGUI itemName;
    [SerializeField] private TextMeshProUGUI itemDescription;
    [SerializeField] private TextMeshProUGUI treatsText;
    [SerializeField] private Button selectButton;

    public MedicalItemData Item { get; private set; }

    /// <param name="treatsLine">"Treats: ..." built by MedicalItemText.TreatsLine from the level's rules.</param>
    public void Setup(MedicalItemData item, string treatsLine, Action onSelected)
    {
        Item = item;

        if (itemIcon != null)
        {
            itemIcon.sprite = item.icon;
            itemIcon.enabled = item.icon != null;
        }

        itemName.text = item.itemName;
        itemDescription.text = item.Description;

        if (treatsText != null)
            treatsText.text = treatsLine;

        selectButton.onClick.RemoveAllListeners();
        selectButton.onClick.AddListener(() =>
        {
            Debug.Log($"Clicked medical item: {item.itemName}");
            onSelected?.Invoke();
        });
    }

    public string ShownName => itemName != null ? itemName.text : null;
    public string ShownDescription => itemDescription != null ? itemDescription.text : null;
    public string ShownTreats => treatsText != null ? treatsText.text : null;

    /// <summary>Same as clicking the button (for keyboard shortcuts and tests).</summary>
    public void Select() => selectButton.onClick.Invoke();
}
