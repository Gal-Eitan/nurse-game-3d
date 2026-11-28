using UnityEngine;
using UnityEngine.Events;

/// Put this on anything the nurse can use (a door, a bed, a cabinet...).
/// Add a Collider to the same object (or a child) and hook up "On Interact" in the Inspector.
public class NurseInteractable : MonoBehaviour
{
    [Tooltip("Text shown next to [E] when the nurse looks at this object")]
    public string prompt = "Interact";
    public UnityEvent onInteract;

    public void Interact(GameObject who)
    {
        if (onInteract != null) onInteract.Invoke();
    }
}
