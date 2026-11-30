using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class AgentMover : MonoBehaviour
{
    private NavMeshAgent agent;
    private CharacterController cc;

    [SerializeField]
    private NurseFPSController controller;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        cc = GetComponent<CharacterController>();
        if (controller == null) controller = GetComponent<NurseFPSController>();
    }

    void Start()
    {
        if (cc != null)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
        }
    }

    private void OnEnable()
    {
        if (controller != null)
            controller.onMoveCommand.AddListener(moveToTarget);
    }

    private void OnDisable()
    {
        if (controller != null)
            controller.onMoveCommand.RemoveListener(moveToTarget);
    }

    void Update()
    {
        if (agent == null || !agent.isOnNavMesh) return;

        if (cc != null && controller != null && Cursor.lockState == CursorLockMode.Locked &&
            controller.moveAction.ReadValue<Vector2>().sqrMagnitude > 0.01f)
        {
            if (agent.hasPath) agent.ResetPath();
        }

        if (!agent.pathPending && agent.hasPath)
        {
            float stopDist = Mathf.Max(agent.stoppingDistance, 0.1f);
            if (agent.remainingDistance <= stopDist)
            {
                agent.ResetPath();
            }
            else if (cc != null)
            {
                cc.Move(agent.desiredVelocity * Time.deltaTime);
            }
        }

        if (cc != null)
            agent.nextPosition = transform.position;
    }

    public void moveToTarget(Vector3 target)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        if (cc != null)
            agent.nextPosition = transform.position;

        agent.SetDestination(target);
    }
}
