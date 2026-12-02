using UnityEngine;
using UnityEngine.AI;

public class PatrolState : NPCState
{
    [SerializeField] private NPCState rotationState;
    [SerializeField] private NPCState idleState;

    void Awake()
    {
        if (rotationState == null) rotationState = GetComponent<RotationState>();
        if (idleState == null) idleState = GetComponent<IdleState>();
    }

    public override void Enter(NPCStateManager manager)
    {
        Vector3 origin = manager.transform.position;
        Vector3 rightAxis = manager.transform.right;
        float dist = manager.StepDistance;

        // 1x left of origin, then 2x right from that left point
        Vector3 leftPoint = GetValidNavPoint(origin - rightAxis * dist);
        Vector3 rightPoint = GetValidNavPoint(leftPoint + rightAxis * (dist * 2f));

        for (int i = 0; i < manager.PatrolCycles; i++)
        {
            manager.CommandMove(leftPoint, enqueue: i > 0);
            manager.CommandMove(rightPoint, enqueue: true);
        }
    }

    public override void Tick(NPCStateManager manager)
    {
        if (manager.IsPlayerNear())
        {
            manager.ChangeState(idleState);
            return;
        }

        if (manager.Mover.HasArrived)
        {
            manager.ChangeState(rotationState);
        }
    }

    public override void Exit(NPCStateManager manager)
    {
        manager.Mover.ClearQueueAndStop();
    }

    private Vector3 GetValidNavPoint(Vector3 target)
    {
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            return hit.position;

        return target;
    }
}