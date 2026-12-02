using UnityEngine;

public class RotationState : INPCState
{
    private float rotatedDegrees;

    public void Enter(NPCStateManager manager)
    {
        rotatedDegrees = 0f;
    }

    public void Tick(NPCStateManager manager)
    {
        if (manager.IsPlayerNear())
        {
            manager.ChangeState(manager.IdleState);
            return;
        }

        float totalDegrees = 360f * manager.RotationCount;
        float step = manager.RotationSpeed * Time.deltaTime;
        float angle = Mathf.Min(step, totalDegrees - rotatedDegrees);

        manager.Mover.Rotate(angle);
        rotatedDegrees += angle;

        if (rotatedDegrees >= totalDegrees)
        {
            manager.ChangeState(manager.PatrolState);
        }
    }

    public void Exit(NPCStateManager manager) { }
}