using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Bottom-left panel: the medicines the player is currently holding.</summary>
public class SelectedMedicinePanel : MonoBehaviour
{
    [SerializeField] private RectTransform content;
    [SerializeField] private SelectedMedicineRow rowPrefab;
    [SerializeField] private TMP_Text titleText;

    private readonly List<Medicine> items = new List<Medicine>();
    private readonly Dictionary<Medicine, SelectedMedicineRow> rows = new Dictionary<Medicine, SelectedMedicineRow>();

    public IReadOnlyList<Medicine> Items => items;
    public event Action ListChanged;

    public void SetTitle(string title) => titleText.text = title;

    public bool AddItem(Medicine medicine)
    {
        if (medicine == null || rows.ContainsKey(medicine)) return false;
        SelectedMedicineRow row = Instantiate(rowPrefab, content);
        row.Setup(medicine);
        rows.Add(medicine, row);
        items.Add(medicine);
        ListChanged?.Invoke();
        return true;
    }

    public bool RemoveItem(Medicine medicine)
    {
        if (medicine == null || !rows.TryGetValue(medicine, out SelectedMedicineRow row)) return false;
        Destroy(row.gameObject);
        rows.Remove(medicine);
        items.Remove(medicine);
        ListChanged?.Invoke();
        return true;
    }

    public void Clear()
    {
        foreach (var row in rows.Values) Destroy(row.gameObject);
        rows.Clear();
        items.Clear();
        ListChanged?.Invoke();
    }
}
