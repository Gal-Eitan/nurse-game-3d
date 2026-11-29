using UnityEngine;

public class SetPatientScript : MonoBehaviour
{
        [SerializeField]
        private bool isOccupied=false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        SetPatient(isOccupied);
    }
    public void SetPatient(bool withPatient)
    {
        gameObject.transform.Find("EmptyBed").gameObject.SetActive(!withPatient);
        gameObject.transform.Find("WithPatient").gameObject.SetActive(withPatient);

    }
}
