using TMPro;
using UnityEngine;

public class RoomRow : MonoBehaviour
{
    [SerializeField] private TMP_Text roomText;
    [SerializeField] private GameObject statusIconRoot;
    [SerializeField] private UnityEngine.UI.Image statusImage;
    [SerializeField] private GameObject medicineGroup;
    [SerializeField] private TMP_Text medicineText;

    [SerializeField] private Color critical = new Color(0.85f, 0.15f, 0.15f);
    [SerializeField] private Color warning = new Color(0.95f, 0.75f, 0.10f);
    [SerializeField] private Color normal = new Color(0.20f, 0.70f, 0.25f);

    public void Setup(RoomEntry entry)
    {
        roomText.text = entry.roomName;

        bool hasMedicine = entry.medicine != null;
        medicineGroup.SetActive(hasMedicine);
        if (hasMedicine) medicineText.text = entry.medicine.displayName;

        bool showStatus = !hasMedicine && entry.status != RoomStatus.None;
        statusIconRoot.SetActive(showStatus);
        if (showStatus)
        {
            switch (entry.status)
            {
                case RoomStatus.Critical: statusImage.color = critical; break;
                case RoomStatus.Warning: statusImage.color = warning; break;
                default: statusImage.color = normal; break;
            }
        }
    }
}
