using UnityEngine;

public class VendingMachine : MonoBehaviour
{
    public enum StatType
    {
        Energy,
        Wakefulness
    }

    [Header("Vending Machine Settings")]
    [SerializeField] private StatType statToRestore;

    [SerializeField, Min(0f)]
    private float restoreAmount = 20f;

    public void Interact(PlayerStats playerStats)
    {
        Debug.Log("Vending machine interaction triggered!");

        if (playerStats == null)
        {
            Debug.LogError("PlayerStats reference is missing!");
            return;
        }

        if (restoreAmount <= 0f)
        {
            Debug.LogWarning("Invalid restoration amount!");
            return;
        }

        switch (statToRestore)
        {
            case StatType.Energy:
                playerStats.RestoreEnergy(restoreAmount);
                Debug.Log($"Restoring {restoreAmount}% energy.");

                // Notify the tutorial.
                TutorialEvents.RaiseFoodConsumed();
                break;

            case StatType.Wakefulness:
                playerStats.RestoreWakefulness(restoreAmount);
                Debug.Log($"Restoring {restoreAmount}% wakefulness.");

                // Notify the tutorial.
                TutorialEvents.RaiseDrinkConsumed();
                break;
        }
    }
}