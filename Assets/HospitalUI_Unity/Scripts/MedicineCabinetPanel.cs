using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Right-hand panel ("Medicines in the cabinet"). Starts empty.
/// Call AddItem / RemoveItem / Clear at runtime and the visible list updates automatically.
/// </summary>
public class MedicineCabinetPanel : MonoBehaviour
{
    [Header("References (wired by the prefab)")]
    [SerializeField] private RectTransform content;
    [SerializeField] private MedicineRow rowPrefab;
    [SerializeField] private UnityEngine.UI.Button takeButton;

    [Header("Description popup")]
    [SerializeField] private GameObject descriptionPopup;
    [SerializeField] private TMP_Text descriptionTitle;
    [SerializeField] private TMP_Text descriptionBody;
    [SerializeField] private UnityEngine.UI.Button descriptionCloseButton;

    private readonly List<Medicine> items = new List<Medicine>();
    private readonly Dictionary<Medicine, MedicineRow> rows = new Dictionary<Medicine, MedicineRow>();
    private Medicine selected;

    public IReadOnlyList<Medicine> Items => items;
    public Medicine Selected => selected;

    /// <summary>Fired after any add / remove / clear.</summary>
    public event Action ListChanged;
    /// <summary>Fired when the row's Select button is pressed.</summary>
    public event Action<Medicine> MedicineSelected;
    /// <summary>Fired when the row's Description button is pressed.</summary>
    public event Action<Medicine> DescriptionRequested;
    /// <summary>Fired when the Take button is pressed. The medicine is removed from the list first.</summary>
    public event Action<Medicine> MedicineTaken;

    private void Awake()
    {
        takeButton.onClick.AddListener(TakeSelected);
        descriptionCloseButton.onClick.AddListener(HideDescription);
        descriptionPopup.SetActive(false);
    }

    public bool AddItem(Medicine medicine)
    {
        if (medicine == null || rows.ContainsKey(medicine)) return false;

        MedicineRow row = Instantiate(rowPrefab, content);
        row.Setup(medicine, Select, ShowDescription);
        rows.Add(medicine, row);
        items.Add(medicine);
        ListChanged?.Invoke();
        return true;
    }

    public bool RemoveItem(Medicine medicine)
    {
        if (medicine == null || !rows.TryGetValue(medicine, out MedicineRow row)) return false;

        Destroy(row.gameObject);
        rows.Remove(medicine);
        items.Remove(medicine);
        if (selected == medicine) selected = null;
        ListChanged?.Invoke();
        return true;
    }

    public void Clear()
    {
        foreach (var row in rows.Values) Destroy(row.gameObject);
        rows.Clear();
        items.Clear();
        selected = null;
        ListChanged?.Invoke();
    }

    public void Select(Medicine medicine)
    {
        if (selected != null && rows.TryGetValue(selected, out MedicineRow previous)) previous.SetSelected(false);
        selected = medicine;
        if (selected != null && rows.TryGetValue(selected, out MedicineRow current)) current.SetSelected(true);
        MedicineSelected?.Invoke(medicine);
    }

    public void ShowDescription(Medicine medicine)
    {
        descriptionTitle.text = medicine.displayName;
        descriptionBody.text = string.IsNullOrEmpty(medicine.description) ? "-" : medicine.description;
        descriptionPopup.SetActive(true);
        descriptionPopup.transform.SetAsLastSibling();
        DescriptionRequested?.Invoke(medicine);
    }

    public void HideDescription() => descriptionPopup.SetActive(false);

    private void TakeSelected()
    {
        if (selected == null) return;
        Medicine taken = selected;
        RemoveItem(taken);
        MedicineTaken?.Invoke(taken);
    }
}
