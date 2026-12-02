using UnityEngine;
using UnityEngine.AI;

public class GetOutState : NPCState
{

    [SerializeField]
    private Transform ExitPoint;

    

    public override void Enter(NPCStateManager manager)
    {
        var agent = manager.GetComponent<NavMeshAgent>();
Debug.Log($"OnNavMesh: {agent.isOnNavMesh} | HasPath: {agent.hasPath} | Pending: {agent.pathPending} | Status: {agent.pathStatus}");
        manager.CommandMove(ExitPoint.position,false);
    }

    public override void Tick(NPCStateManager manager)
    {
        if (manager.Mover.HasArrived)
        {
            manager.gameObject.SetActive(false);
        }
        
    }

    public override void Exit(NPCStateManager manager)
    {
        manager.Mover.ClearQueueAndStop();
    }

    
}