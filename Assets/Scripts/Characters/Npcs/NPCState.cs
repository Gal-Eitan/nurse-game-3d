using Unity.VisualScripting;
using UnityEngine;

public abstract class NPCState : MonoBehaviour
{
    public abstract void Enter(NPCStateManager manager);
    public abstract void Tick(NPCStateManager manager);
    public abstract void Exit(NPCStateManager manager);
}