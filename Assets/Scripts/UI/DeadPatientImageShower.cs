using System;
using UnityEngine;

public class DeadPatientImageShower : MonoBehaviour
{
    [SerializeField]
    private UnityEngine.UI.Image deadPatientImage;
    private float timer;
    [SerializeField] private float displayDuration = 1f;
    [SerializeField] private bool showAnimationOnDeath;


    [SerializeField] private PatientRequestTracker tracker;
    private void OnEnable()
    {
        if (tracker == null)
            tracker = FindAnyObjectByType<PatientRequestTracker>();

        if (tracker != null)
            tracker.PatientDied += OnPatientDied;
    }

    private void OnDisable()
    {
        if (tracker != null)
            tracker.PatientDied -= OnPatientDied;
    }

    private void OnPatientDied(BasePatient patient)
    {
        
        ShowAnimation();
    }

    private void ShowAnimation()
    {
        Debug.Log("ShowAnimation");

        if (!showAnimationOnDeath)
            {
                return;
            }
        Debug.Log("starting to show");
        timer = displayDuration;

        Color color = deadPatientImage.color;
        color.a = 1f;
        deadPatientImage.color = color;
        deadPatientImage.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (timer <= 0f) return;

        timer -= Time.deltaTime;
        opacityFromLogarithmicFunction(timer, displayDuration);

        if (timer <= 0f)
        {
            deadPatientImage.gameObject.SetActive(false);
        }
    }

    private void opacityFromLogarithmicFunction(float timer, float displayDuration)
    {
        

        float elapsedProgress = 1f - Mathf.Clamp01(timer / Mathf.Max(displayDuration, 0.0001f));

        float holdRatio = 0.2f;
        float opacity;

        if (elapsedProgress <= holdRatio)
        {
            opacity = 1f;
        }
        else
        {
            float fadeProgress = Mathf.InverseLerp(holdRatio, 1f, elapsedProgress);
            opacity = 1f - Mathf.Pow(fadeProgress, 2f);
        }

        Color color = deadPatientImage.color;
        color.a = opacity;
        deadPatientImage.color = color;
    }

}
