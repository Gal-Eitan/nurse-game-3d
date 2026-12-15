using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider2D))]
public class TutorialTrigger : MonoBehaviour
{
    [Header("Tutorial Settings")]
    [SerializeField] private TutorialManager tutorial;
    [SerializeField] private TutorialStage requiredStage;
    [SerializeField] private bool triggerOnce = true;

    [Header("Events")]
    [SerializeField] private UnityEvent onPlayerEntered;

    private bool triggered;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (triggerOnce && triggered)
            return;

        if (tutorial == null)
            return;

        if (tutorial.CurrentStage != requiredStage)
            return;

        triggered = true;

        onPlayerEntered?.Invoke();
    }
}