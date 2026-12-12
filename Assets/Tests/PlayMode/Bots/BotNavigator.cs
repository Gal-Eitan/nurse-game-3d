using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Walks the nurse along NavMesh paths using only the move key and mouse look (BotBody), so walls,
/// corridors, walking speed and collisions apply. Re-plans when it drifts or stops making progress
/// and reports itself stuck if repeated re-planning doesn't help.
/// </summary>
public class BotNavigator
{
    private const float CornerReachedDistance = 0.35f;
    private const float FacingToleranceDegrees = 30f;
    private const float SampleRadius = 1.5f;
    private const float StuckWindowSeconds = 4f;
    private const float StuckMinProgress = 0.3f;
    private const int MaxReplansWhileStuck = 4;

    private readonly BotBody body;
    private readonly NavMeshPath path = new();
    private Vector3 destination;
    private float arriveDistance;
    private int corner;
    private Vector3 windowStart;
    private float windowTimer;
    private int stuckReplans;
    private Vector3 lastPosition;

    public bool IsMoving { get; private set; }
    public bool IsStuck { get; private set; }
    public float DistanceTravelled { get; private set; }

    public BotNavigator(BotBody body)
    {
        this.body = body;
        lastPosition = body.Position;
    }

    public bool GoTo(Vector3 target, float arrive)
    {
        destination = target;
        arriveDistance = arrive;
        IsStuck = false;
        stuckReplans = 0;
        windowStart = body.Position;
        windowTimer = 0f;
        IsMoving = Replan();
        return IsMoving;
    }

    public void Stop()
    {
        IsMoving = false;
        body.Input.Forward = false;
        body.Input.Sprint = false;
    }

    public bool Arrived => !IsMoving && !IsStuck;

    /// <summary>Walking path length between two points on the NavMesh (infinity when unreachable).</summary>
    public static float PathLength(Vector3 from, Vector3 to)
    {
        if (!NavMesh.SamplePosition(from, out NavMeshHit a, SampleRadius, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(to, out NavMeshHit b, SampleRadius, NavMesh.AllAreas))
            return float.PositiveInfinity;

        var p = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p) || p.status != NavMeshPathStatus.PathComplete)
            return float.PositiveInfinity;

        float length = 0f;
        for (int i = 1; i < p.corners.Length; i++)
            length += Vector3.Distance(p.corners[i - 1], p.corners[i]);
        return length;
    }

    /// <summary>Call every frame (also when idle, to measure distance travelled).</summary>
    public void Tick(bool sprint)
    {
        Vector3 pos = body.Position;
        DistanceTravelled += Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(lastPosition.x, 0f, lastPosition.z));
        lastPosition = pos;

        if (!IsMoving)
            return;

        if (Flat(pos - destination) <= arriveDistance)
        {
            Stop();
            return;
        }

        while (corner < path.corners.Length - 1 && Flat(pos - path.corners[corner]) <= CornerReachedDistance)
            corner++;

        Vector3 next = corner < path.corners.Length ? path.corners[corner] : destination;
        float yawError = body.TurnTowards(new Vector3(next.x, body.Eye.y, next.z), includePitch: false);
        bool facing = yawError <= FacingToleranceDegrees;
        body.Input.Forward = facing;
        body.Input.Sprint = sprint && facing;

        CheckProgress(pos);
    }

    private void CheckProgress(Vector3 pos)
    {
        windowTimer += Time.deltaTime;
        if (windowTimer < StuckWindowSeconds)
            return;

        bool progressed = Flat(pos - windowStart) >= StuckMinProgress;
        windowStart = pos;
        windowTimer = 0f;
        if (progressed)
        {
            stuckReplans = 0;
            return;
        }

        if (++stuckReplans > MaxReplansWhileStuck || !Replan())
        {
            Stop();
            IsStuck = true;
        }
    }

    private bool Replan()
    {
        corner = 0;
        if (!NavMesh.SamplePosition(body.Position, out NavMeshHit start, SampleRadius, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(destination, out NavMeshHit end, SampleRadius, NavMesh.AllAreas))
            return false;

        return NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) &&
               path.status == NavMeshPathStatus.PathComplete;
    }

    private static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
}
