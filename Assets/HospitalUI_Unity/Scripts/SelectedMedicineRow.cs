using TMPro;
using UnityEngine;

public class SelectedMedicineRow : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;

    public void Setup(Medicine medicine) => nameText.text = medicine.displayName;
}
