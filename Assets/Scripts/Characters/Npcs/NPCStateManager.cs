using UnityEngine;
using UnityEngine.Events;

public class NPCStateManager : MonoBehaviour, IMoveCommander
{
    [Header("References")]
    [SerializeField] private AgentMover mover;
    [SerializeField] private Transform player;

    [Header("Detection")]
    [SerializeField] private float detectionDistance = 5f;

    [Header("Patrol Settings")]
    [SerializeField] private float stepDistance = 3f;
    [SerializeField] private int patrolCycles = 3;

    [Header("Rotation Settings")]
    [SerializeField] private float rotationSpeed = 180f; // Degrees per second
    [SerializeField] private int rotationCount = 3;

    [SerializeField]
    private NPCState currentState;
    private readonly UnityEvent<Vector3> onMoveCommand = new UnityEvent<Vector3>();

    // Cached state instances
    //public PatrolState PatrolState { get; private set; }
    //public RotationState RotationState { get; private set; }
    //public IdleState IdleState { get; private set; }
    
    //[SerializeField]  int rotationCount = 3;
    public AgentMover Mover => mover;
    public float StepDistance => stepDistance;
    public int PatrolCycles => patrolCycles;
    public float RotationSpeed => rotationSpeed;
    public int RotationCount => rotationCount;

    void Awake()
    {
        if (mover == null) mover = GetComponent<AgentMover>();

        //PatrolState = new PatrolState();
        //RotationState = new RotationState();
        //IdleState = new IdleState();
    }

    void Start()
    {
        currentState?.Enter(this);
        //ChangeState(PatrolState);
    }

    void Update()
    {
        currentState?.Tick(this);
    }

    public void ChangeState(NPCState newState)
    {
        currentState?.Exit(this);
        currentState = newState;
        currentState?.Enter(this);
    }

    public bool IsPlayerNear()
    {
        if (player == null) return false;
        return Vector3.Distance(transform.position, player.position) < detectionDistance;
    }

    public void CommandMove(Vector3 target, bool enqueue = false)
    {
        if (mover != null)
            mover.enqueueCommands = enqueue;

        onMoveCommand.Invoke(target);
    }

    // IMoveCommander implementation
    public UnityEvent<Vector3> GetOnMoveCommand() => onMoveCommand;
    public bool commandWasReset() => false;
}