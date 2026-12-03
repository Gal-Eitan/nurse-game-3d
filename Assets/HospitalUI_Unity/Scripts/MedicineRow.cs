using System;
using TMPro;
using UnityEngine;

/// <summary>One row in the medicine cabinet list: name + Select button + Description button.</summary>
public class MedicineRow : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private UnityEngine.UI.Button selectButton;
    [SerializeField] private UnityEngine.UI.Button descriptionButton;
    [SerializeField] private UnityEngine.UI.Image background;
    [SerializeField] private Color normalColor = new Color(0.10f, 0.10f, 0.10f, 1f);
    [SerializeField] private Color selectedColor = new Color(0.12f, 0.30f, 0.36f, 1f);

    public Medicine Data { get; private set; }

    public void Setup(Medicine medicine, Action<Medicine> onSelect, Action<Medicine> onDescription)
    {
        Data = medicine;
        nameText.text = medicine.displayName;

        selectButton.onClick.RemoveAllListeners();
        selectButton.onClick.AddListener(() => onSelect?.Invoke(Data));

        descriptionButton.onClick.RemoveAllListeners();
        descriptionButton.onClick.AddListener(() => onDescription?.Invoke(Data));

        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        background.color = selected ? selectedColor : normalColor;
    }
}
