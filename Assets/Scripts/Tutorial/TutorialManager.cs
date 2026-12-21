using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Walks the player through the basics, one task at a time. Every stage ends only when the player
/// actually does what it asks: walk and look around, sprint, check on a patient, fetch and deliver the
/// right item, eat and drink at the vending machines. There is no Continue button to skip a stage.
/// Movement and sprinting are measured from the nurse's own movement (NurseFPSController); the other
/// tasks come from the same gameplay events as a real shift (TutorialEvents, the patient's events).
/// </summary>
public class TutorialManager : MonoBehaviour
{
    [SerializeField] private TutorialUI tutorialUI;
    [Tooltip("The player's nurse; found in the scene when not assigned.")]
    [SerializeField] private NurseFPSController nurse;
    [Tooltip("The player's stats; found in the scene when not assigned.")]
    [SerializeField] private PlayerStats playerStats;

    [Header("Practice goals")]
    [Tooltip("Metres the nurse must walk in the movement stage.")]
    [SerializeField, Min(0f)] private float walkDistance = 3f;
    [Tooltip("Degrees the nurse must turn with the mouse in the movement stage.")]
    [SerializeField, Min(0f)] private float lookDegrees = 90f;
    [Tooltip("Metres the nurse must cover while sprinting in the sprint stage.")]
    [SerializeField, Min(0f)] private float sprintDistance = 5f;
    [Tooltip("Seconds the 'shift begins' message stays on screen.")]
    [SerializeField, Min(0f)] private float shiftStartMessageSeconds = 5f;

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

    private float walked;
    private float turned;
    private float sprinted;
    private Vector3 lastPosition;
    private float lastYaw;

    public TutorialStage CurrentStage { get; private set; }

    private string Symptom => firstTutorialPatient != null && firstTutorialPatient.CurrentSymptom != null
        ? firstTutorialPatient.CurrentSymptom.DisplayName
        : "the symptom";

    private void Start()
    {
        if (nurse == null)
            nurse = FindAnyObjectByType<NurseFPSController>();
        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        DisableAllPatientRequests();
        SetStage(TutorialStage.Movement);
    }

    // ------------------------------------------------------------- stages

    private void SetStage(TutorialStage stage)
    {
        CurrentStage = stage;
        Debug.Log($"Tutorial stage: {stage}");
        UpdateArrows(stage);

        switch (stage)
        {
            case TutorialStage.Movement:
                ResetPractice();
                tutorialUI.ShowMessage(
                    "Welcome to Last Shift!",
                    "You're the nurse on the night shift. Walk with WASD and look around with the mouse.");
                break;

            case TutorialStage.Sprint:
                ResetPractice();
                tutorialUI.ShowMessage(
                    "Sprint",
                    "Hold Shift while walking forward to sprint. It gets you there faster, " +
                    "but you get hungry 50% faster while you sprint. Sprint a few steps.");
                break;

            case TutorialStage.CheckPatient:
                StartFirstRequest();
                break;

            case TutorialStage.GrabItem:
                tutorialUI.ShowMessage(
                    "Find a treatment",
                    $"The patient has {Symptom}. Open the supply closet with E and read each item's " +
                    $"description. Take one that treats {Symptom}.");
                break;

            case TutorialStage.DeliverItem:
                tutorialUI.ShowMessage(
                    "Treat the patient",
                    $"Bring it to the patient with {Symptom} and press E.");
                break;

            case TutorialStage.Hunger:
                tutorialUI.ShowMessage(
                    "Hunger",
                    "Walking makes you hungry, and sprinting even more so. If your hunger bar runs out, " +
                    "your shift is over. Go to the food machine and press E to eat.");
                // From here on you also get tired, as in a real shift (it was paused while learning to move).
                if (playerStats != null)
                    playerStats.StartWakefulnessDrain();
                onHungerStage?.Invoke();
                break;

            case TutorialStage.Wakefulness:
                tutorialUI.ShowMessage(
                    "Wakefulness",
                    "You get tired as the shift goes on, even standing still. If your wakefulness bar " +
                    "runs out, you fall asleep. Go to the coffee machine and press E to drink.");
                onWakefulnessStage?.Invoke();
                break;

            case TutorialStage.Completed:
                tutorialUI.ShowMessage(
                    "Your shift begins!",
                    "Treat your patients before their requests run out, and keep your hunger and " +
                    "wakefulness up until the shift ends.");
                EnableAllPatientRequests();
                onTutorialCompleted?.Invoke();
                StartCoroutine(HideAfter(shiftStartMessageSeconds));
                Debug.Log("Tutorial completed!");
                break;
        }
    }

    private IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (CurrentStage == TutorialStage.Completed)
            tutorialUI.Hide();
    }

    private void StartFirstRequest()
    {
        if (firstTutorialPatient == null)
        {
            Debug.LogError("First tutorial patient is not assigned!");
            return;
        }

        if (!firstTutorialPatient.HasActiveRequest)
            firstTutorialPatient.GenerateTutorialRequest();

        if (!HasValidTutorialRequest())
        {
            Debug.LogError("Failed to generate tutorial request!");
            return;
        }

        tutorialUI.ShowMessage(
            "A patient needs you",
            "Follow the marker to the patient, look at them and press E to see what's wrong.");
        onFirstRequest?.Invoke();
    }

    private bool HasValidTutorialRequest() =>
        firstTutorialPatient != null &&
        firstTutorialPatient.HasActiveRequest &&
        firstTutorialPatient.CurrentSymptom != null;

    // ------------------------------------------------------------- practice (movement and sprint)

    private void ResetPractice()
    {
        walked = turned = sprinted = 0f;
        if (nurse == null)
            return;

        lastPosition = nurse.transform.position;
        lastYaw = nurse.transform.eulerAngles.y;
    }

    private void Update()
    {
        if (nurse == null || (CurrentStage != TutorialStage.Movement && CurrentStage != TutorialStage.Sprint))
            return;

        Vector3 position = nurse.transform.position;
        Vector3 step = position - lastPosition;
        float moved = new Vector2(step.x, step.z).magnitude;
        float yaw = nurse.transform.eulerAngles.y;
        float turn = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
        lastPosition = position;
        lastYaw = yaw;

        if (CurrentStage == TutorialStage.Movement)
        {
            walked += moved;
            turned += turn;
            if (walked >= walkDistance && turned >= lookDegrees)
                SetStage(TutorialStage.Sprint);
        }
        else if (nurse.IsSprinting)
        {
            sprinted += moved;
            if (sprinted >= sprintDistance)
                SetStage(TutorialStage.CheckPatient);
        }
    }

    // ------------------------------------------------------------- task handlers

    /// <summary>Pressing E on the patient (empty-handed, or with a wrong item) shows what's wrong.</summary>
    private void OnPatientChecked(BasePatient patient, ItemData _) => OnPatientChecked(patient);

    private void OnPatientChecked(BasePatient patient)
    {
        if (CurrentStage == TutorialStage.CheckPatient && patient == firstTutorialPatient)
            SetStage(TutorialStage.GrabItem);
    }

    public void OnItemPickedUp(ItemData item)
    {
        bool lookingForIt = CurrentStage == TutorialStage.CheckPatient || CurrentStage == TutorialStage.GrabItem;
        if (!lookingForIt || item == null || !HasValidTutorialRequest())
            return;

        if (firstTutorialPatient.CanBeTreatedBy(item))
            SetStage(TutorialStage.DeliverItem);
    }

    public void OnRequestFulfilled()
    {
        bool treating = CurrentStage == TutorialStage.CheckPatient ||
                        CurrentStage == TutorialStage.GrabItem ||
                        CurrentStage == TutorialStage.DeliverItem;
        if (treating && !firstTutorialPatient.HasActiveRequest)
            SetStage(TutorialStage.Hunger);
    }

    public void OnFoodConsumed()
    {
        if (CurrentStage == TutorialStage.Hunger)
            SetStage(TutorialStage.Wakefulness);
    }

    public void OnDrinkConsumed()
    {
        if (CurrentStage == TutorialStage.Wakefulness)
            SetStage(TutorialStage.Completed);
    }

    // ------------------------------------------------------------- event subscriptions

    private void OnEnable()
    {
        TutorialEvents.ItemPickedUp += OnItemPickedUp;
        TutorialEvents.RequestFulfilled += OnRequestFulfilled;
        TutorialEvents.FoodConsumed += OnFoodConsumed;
        TutorialEvents.DrinkConsumed += OnDrinkConsumed;
        if (firstTutorialPatient != null)
        {
            firstTutorialPatient.TreatmentRejected += OnPatientChecked;
            firstTutorialPatient.Inspected += OnPatientChecked;
        }
    }

    private void OnDisable()
    {
        TutorialEvents.ItemPickedUp -= OnItemPickedUp;
        TutorialEvents.RequestFulfilled -= OnRequestFulfilled;
        TutorialEvents.FoodConsumed -= OnFoodConsumed;
        TutorialEvents.DrinkConsumed -= OnDrinkConsumed;
        if (firstTutorialPatient != null)
        {
            firstTutorialPatient.TreatmentRejected -= OnPatientChecked;
            firstTutorialPatient.Inspected -= OnPatientChecked;
        }
    }

    // ------------------------------------------------------------- arrows

    private static void SetArrowActive(GameObject arrow, bool active)
    {
        if (arrow != null)
            arrow.SetActive(active);
    }

    private void UpdateArrows(TutorialStage stage)
    {
        SetArrowActive(patientArrow, stage == TutorialStage.CheckPatient || stage == TutorialStage.DeliverItem);
        SetArrowActive(foodArrow, stage == TutorialStage.Hunger);
        SetArrowActive(drinkArrow, stage == TutorialStage.Wakefulness);
        if (itemSpawnerArrows != null)
            foreach (GameObject arrow in itemSpawnerArrows)
                SetArrowActive(arrow, stage == TutorialStage.GrabItem);
    }

    // ------------------------------------------------------------- patient requests

    private void DisableAllPatientRequests()
    {
        if (allPatients != null)
            foreach (BasePatient patient in allPatients)
                if (patient != null) patient.DisableAutomaticRequests();

        if (firstTutorialPatient != null)
            firstTutorialPatient.DisableAutomaticRequests();
    }

    private void EnableAllPatientRequests()
    {
        if (allPatients != null)
            foreach (BasePatient patient in allPatients)
                if (patient != null) patient.EnableAutomaticRequests();

        if (firstTutorialPatient != null)
            firstTutorialPatient.EnableAutomaticRequests();
    }
}
