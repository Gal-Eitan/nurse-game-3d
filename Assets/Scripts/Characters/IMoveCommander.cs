using UnityEngine;
using UnityEngine.Events;

public interface IMoveCommander
{
    public UnityEvent<Vector3> GetOnMoveCommand();
    public bool commandWasReset();
}
