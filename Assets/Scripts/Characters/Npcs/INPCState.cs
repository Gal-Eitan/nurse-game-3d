using Unity.VisualScripting;
using UnityEngine;

public interface INPCState
{
    void Enter(NPCStateManager manager);
    void Tick(NPCStateManager manager);
    void Exit(NPCStateManager manager);
}