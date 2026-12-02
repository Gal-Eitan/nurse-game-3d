using UnityEngine;

public class RotationState : NPCState
{
    [SerializeField] private NPCState patrolState;
    [SerializeField] private NPCState idleState;

    private float rotatedDegrees;

    void Awake()
    {
        if (patrolState == null) patrolState = GetComponent<PatrolState>();
        if (idleState == null) idleState = GetComponent<IdleState>();
    }

    public override void Enter(NPCStateManager manager)
    {
        rotatedDegrees = 0f;
    }

    public override void Tick(NPCStateManager manager)
    {
        if (manager.IsPlayerNear())
        {
            manager.ChangeState(idleState);
            return;
        }

        float totalDegrees = 360f * manager.RotationCount;
        float step = manager.RotationSpeed * Time.deltaTime;
        float angle = Mathf.Min(step, totalDegrees - rotatedDegrees);

        manager.Mover.Rotate(angle);
        rotatedDegrees += angle;

        if (rotatedDegrees >= totalDegrees)
        {
            manager.ChangeState(patrolState);
        }
    }

    public override void Exit(NPCStateManager manager) { }
}