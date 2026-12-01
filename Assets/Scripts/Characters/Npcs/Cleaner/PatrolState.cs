using UnityEngine;
using UnityEngine.AI;

public class PatrolState : INPCState
{
    public void Enter(NPCStateManager manager)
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

    public void Tick(NPCStateManager manager)
    {
        if (manager.IsPlayerNear())
        {
            manager.ChangeState(manager.IdleState);
            return;
        }

        if (manager.Mover.HasArrived)
        {
            manager.ChangeState(manager.RotationState);
        }
    }

    public void Exit(NPCStateManager manager)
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