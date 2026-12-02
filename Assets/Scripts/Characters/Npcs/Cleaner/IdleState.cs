using UnityEngine;

public class IdleState : NPCState
{
    [SerializeField] private NPCState rotationState;

    void Awake()
    {
        if (rotationState == null) rotationState = GetComponent<RotationState>();
    }

    public override void Enter(NPCStateManager manager)
    {
        manager.Mover.ClearQueueAndStop();
    }

    public override void Tick(NPCStateManager manager)
    {
        if (!manager.IsPlayerNear())
        {
            manager.ChangeState(rotationState);
        }
    }

    public override void Exit(NPCStateManager manager) { }
}