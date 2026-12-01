public class IdleState : INPCState
{
    public void Enter(NPCStateManager manager)
    {
        manager.Mover.ClearQueueAndStop();
    }

    public void Tick(NPCStateManager manager)
    {
        if (!manager.IsPlayerNear())
        {
            manager.ChangeState(manager.RotationState);
        }
    }

    public void Exit(NPCStateManager manager) { }
}