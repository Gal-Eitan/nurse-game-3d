using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

[RequireComponent(typeof(NavMeshAgent))]
public class AgentMover : MonoBehaviour
{
    private NavMeshAgent agent;
    private CharacterController cc;
    private readonly Queue<Vector3> targetQueue = new Queue<Vector3>();
    public bool enqueueCommands = true;

    [SerializeField]
    private MonoBehaviour controllerSource;
    private IMoveCommander controller;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        cc = GetComponent<CharacterController>();

        if (controllerSource != null)
            controller = controllerSource as IMoveCommander;

        if (controller == null)
            controller = GetComponent<IMoveCommander>();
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
            controller.GetOnMoveCommand().AddListener(moveToTarget);
    }

    private void OnDisable()
    {
        if (controller != null)
            controller.GetOnMoveCommand().RemoveListener(moveToTarget);
    }

    void Update()
    {
        if (agent == null || !agent.isOnNavMesh) return;

        if (cc != null && controller != null && Cursor.lockState == CursorLockMode.Locked &&
            controller.commandWasReset())
        {
            ClearQueueAndStop(); // <-- CHANGED (was: if (agent.hasPath) agent.ResetPath();)
        }

        if (!agent.pathPending && agent.hasPath)
        {
            float stopDist = Mathf.Max(agent.stoppingDistance, 0.1f);
            if (agent.remainingDistance <= stopDist)
            {
                // <-- CHANGED (was: agent.ResetPath();)
                if (targetQueue.Count > 0)
                    MoveToNextInQueue();
                else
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
        if (enqueueCommands)
        {
            EnqueueTarget(target);
        }
        else
        {
            targetQueue.Clear();
            if (agent == null || !agent.isOnNavMesh) return;

            if (cc != null)
                agent.nextPosition = transform.position;

            agent.SetDestination(target);
        }
    }

    public void EnqueueTarget(Vector3 target)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        targetQueue.Enqueue(target);

        if (!agent.pathPending && !agent.hasPath)
            MoveToNextInQueue();
    }

    public void SetTargetQueue(IEnumerable<Vector3> targets)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        ClearQueueAndStop();
        foreach (Vector3 target in targets)
            targetQueue.Enqueue(target);

        MoveToNextInQueue();
    }

    public void ClearQueueAndStop()
    {
        targetQueue.Clear();
        if (agent != null && agent.isOnNavMesh && (agent.hasPath || agent.pathPending))
            agent.ResetPath();
    }

    private void MoveToNextInQueue()
    {
        if (targetQueue.Count == 0) return;

        if (cc != null)
            agent.nextPosition = transform.position;

        agent.SetDestination(targetQueue.Dequeue());
    }
    public bool HasArrived => agent != null && !agent.pathPending && !agent.hasPath && targetQueue.Count == 0;
    public void Rotate(float yDegrees)
    {
        transform.Rotate(0f, yDegrees, 0f);
    }
}
