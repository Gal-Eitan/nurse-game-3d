using UnityEngine;
using UnityEngine.Events;

public class TutorialManager : MonoBehaviour
{
    [SerializeField] private TutorialUI tutorialUI;

    [Header("Tutorial Events")]
    [SerializeField] private UnityEvent onFirstRequest;
    [SerializeField] private UnityEvent onHungerStage;
    [SerializeField] private UnityEvent onWakefulnessStage;
    [SerializeField] private UnityEvent onTutorialCompleted;

    [Header("Tutorial Arrows")]
    [SerializeField] private GameObject patientArrow;
    [SerializeField] private GameObject[] itemSpawnerArrows;
    [SerializeField] private GameObject foodArrow;
    [SerializeField] private GameObject drinkArrow;

    [Header("Tutorial Patients")]
    [SerializeField] private BasePatient[] allPatients;
    [SerializeField] private BasePatient firstTutorialPatient;

    public TutorialStage CurrentStage { get; private set; }

    private void Start()
    {
        DisableAllPatientRequests();
        SetStage(TutorialStage.Introduction);
    }

    private void SetStage(TutorialStage stage)
    {
        CurrentStage = stage;

        Debug.Log($"Tutorial stage: {stage}");

        UpdateArrows(stage);

        switch (stage)
        {
            case TutorialStage.Introduction:
                tutorialUI.ShowMessage(
                    "Welcome to Last Shift!",
                    "Respond to patient requests while managing " +
                    "your hunger and wakefulness. Move with WASD.",
                    true
                );
                break;

            case TutorialStage.FirstRequest:
                StartFirstRequest();
                break;

            case TutorialStage.GrabItem:
                tutorialUI.ShowMessage(
                    "Find a treatment",
                    "Check the medical supplies for something that treats " +
                    $"{firstTutorialPatient.CurrentSymptom.DisplayName}. " +
                    "Read each item's description."
                );
                break;

            case TutorialStage.DeliverItem:
                tutorialUI.ShowMessage(
                    "Treat the patient",
                    "Return to the patient with " +
                    $"{firstTutorialPatient.CurrentSymptom.DisplayName} and press E."
                );
                break;

            case TutorialStage.HungerExplanation:
                tutorialUI.ShowMessage(
                    "Hunger",
                    "Working makes you hungry. Use food vending " +
                    "machines to replenish your hunger meter.",
                    true
                );
                break;

            case TutorialStage.Hunger:
                tutorialUI.ShowMessage(
                    "Get some food",
                    "Go to the food vending machine and eat something."
                );

                onHungerStage?.Invoke();
                break;

            case TutorialStage.WakefulnessExplanation:
                tutorialUI.ShowMessage(
                    "Wakefulness",
                    "You will become tired during your shift. " +
                    "Use drinks vending machines to stay awake.",
                    true
                );
                break;

            case TutorialStage.Wakefulness:
                tutorialUI.ShowMessage(
                    "Get a drink",
                    "Go to the drinks vending machine and drink something."
                );

                onWakefulnessStage?.Invoke();
                break;

            case TutorialStage.FinalExplanation:
                tutorialUI.ShowMessage(
                    "Your shift begins!",
                    "Keep your patients satisfied while managing " +
                    "your hunger and wakefulness until the shift ends.",
                    true
                );
                break;

            case TutorialStage.Completed:
                tutorialUI.Hide();

                EnableAllPatientRequests();

                onTutorialCompleted?.Invoke();

                Debug.Log("Tutorial completed!");
                break;
        }
    }

    // Tutorial request generation.

    private void StartFirstRequest()
    {
        if (firstTutorialPatient == null)
        {
            Debug.LogError("First tutorial patient is not assigned!");

            tutorialUI.ShowMessage(
                "Request error",
                "No tutorial patient is assigned.",
                true
            );

            return;
        }

        if (!firstTutorialPatient.HasActiveRequest)
        {
            firstTutorialPatient.GenerateTutorialRequest();
        }

        if (!HasValidTutorialRequest())
        {
            Debug.LogError("Failed to generate tutorial request!");

            tutorialUI.ShowMessage(
                "Request error",
                "The patient could not generate a request.",
                true
            );

            return;
        }

        Debug.Log(
            $"Tutorial patient has: " +
            $"{firstTutorialPatient.CurrentSymptom.DisplayName}"
        );

        tutorialUI.ShowMessage(
            "First patient",
            $"The patient has " +
            $"{firstTutorialPatient.CurrentSymptom.DisplayName}. " +
            "Press Continue to find a treatment.",
            true
        );

        onFirstRequest?.Invoke();
    }

    private bool HasValidTutorialRequest()
    {
        return firstTutorialPatient != null &&
               firstTutorialPatient.HasActiveRequest &&
               firstTutorialPatient.CurrentSymptom != null;
    }

    // Continue button handler.

    public void OnContinuePressed()
    {
        Debug.Log($"Continue pressed at: {CurrentStage}");

        switch (CurrentStage)
        {
            case TutorialStage.Introduction:
                SetStage(TutorialStage.FirstRequest);
                break;

            case TutorialStage.FirstRequest:
                if (!HasValidTutorialRequest())
                {
                    StartFirstRequest();
                    return;
                }

                SetStage(TutorialStage.GrabItem);
                break;

            case TutorialStage.HungerExplanation:
                SetStage(TutorialStage.Hunger);
                break;

            case TutorialStage.WakefulnessExplanation:
                SetStage(TutorialStage.Wakefulness);
                break;

            case TutorialStage.FinalExplanation:
                SetStage(TutorialStage.Completed);
                break;
        }
    }

    // Tutorial objective handlers.

    public void OnItemPickedUp(ItemData item)
    {
        Debug.Log($"Item picked up: {item?.itemName}");

        if (CurrentStage != TutorialStage.GrabItem)
            return;

        if (!HasValidTutorialRequest())
        {
            Debug.LogWarning("No active tutorial request!");
            return;
        }

        if (item == null)
        {
            Debug.LogWarning("Picked up ItemData is null!");
            return;
        }

        if (!firstTutorialPatient.CurrentSymptom.IsTreatedBy(item))
        {
            Debug.Log(
                $"{item.itemName} doesn't treat " +
                $"{firstTutorialPatient.CurrentSymptom.DisplayName}."
            );

            return;
        }

        Debug.Log("Correct tutorial item picked up!");

        SetStage(TutorialStage.DeliverItem);
    }

    public void OnRequestFulfilled()
    {
        Debug.Log($"Request fulfilled event received at: {CurrentStage}");

        if (CurrentStage != TutorialStage.DeliverItem)
            return;

        SetStage(TutorialStage.HungerExplanation);
    }

    public void OnFoodConsumed()
    {
        if (CurrentStage == TutorialStage.Hunger)
        {
            SetStage(TutorialStage.WakefulnessExplanation);
        }
    }

    public void OnDrinkConsumed()
    {
        if (CurrentStage == TutorialStage.Wakefulness)
        {
            SetStage(TutorialStage.FinalExplanation);
        }
    }

    // Event subscriptions.

    private void OnEnable()
    {
        TutorialEvents.ItemPickedUp += OnItemPickedUp;
        TutorialEvents.RequestFulfilled += OnRequestFulfilled;
        TutorialEvents.FoodConsumed += OnFoodConsumed;
        TutorialEvents.DrinkConsumed += OnDrinkConsumed;
    }

    private void OnDisable()
    {
        TutorialEvents.ItemPickedUp -= OnItemPickedUp;
        TutorialEvents.RequestFulfilled -= OnRequestFulfilled;
        TutorialEvents.FoodConsumed -= OnFoodConsumed;
        TutorialEvents.DrinkConsumed -= OnDrinkConsumed;
    }

    // Tutorial arrows.

    private void SetArrowActive(GameObject arrow, bool active)
    {
        if (arrow != null)
            arrow.SetActive(active);
    }

    private void HideAllArrows()
    {
        SetArrowActive(patientArrow, false);
        SetArrowActive(foodArrow, false);
        SetArrowActive(drinkArrow, false);

        if (itemSpawnerArrows != null)
        {
            foreach (GameObject arrow in itemSpawnerArrows)
            {
                SetArrowActive(arrow, false);
            }
        }
    }

    private void UpdateArrows(TutorialStage stage)
    {
        HideAllArrows();

        switch (stage)
        {
            case TutorialStage.FirstRequest:
            case TutorialStage.DeliverItem:
                SetArrowActive(patientArrow, true);
                break;

            case TutorialStage.GrabItem:
                if (itemSpawnerArrows != null)
                {
                    foreach (GameObject arrow in itemSpawnerArrows)
                    {
                        SetArrowActive(arrow, true);
                    }
                }
                break;

            case TutorialStage.Hunger:
                SetArrowActive(foodArrow, true);
                break;

            case TutorialStage.Wakefulness:
                SetArrowActive(drinkArrow, true);
                break;
        }
    }

    // Patient request control.

    private void DisableAllPatientRequests()
    {
        if (allPatients != null)
        {
            foreach (BasePatient patient in allPatients)
            {
                if (patient != null)
                    patient.DisableAutomaticRequests();
            }
        }

        if (firstTutorialPatient != null)
        {
            firstTutorialPatient.DisableAutomaticRequests();
        }
    }

    private void EnableAllPatientRequests()
    {
        if (allPatients != null)
        {
            foreach (BasePatient patient in allPatients)
            {
                if (patient != null)
                    patient.EnableAutomaticRequests();
            }
        }

        if (firstTutorialPatient != null)
        {
            firstTutorialPatient.EnableAutomaticRequests();
        }
    }
}