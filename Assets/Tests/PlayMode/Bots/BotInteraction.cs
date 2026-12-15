using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Finds where to stand to use something (reachable floor with the target in reach and in sight) and
/// uses it the player's way: aim the crosshair at it and press E.
/// </summary>
public class BotInteraction
{
    private const int ApproachDirections = 16;
    private static readonly float[] ApproachRadii = { 0.9f, 1.2f, 1.5f, 1.8f };
    private const float CapsuleRadius = 0.3f;
    private const float CapsuleHeight = 1.6f;

    private readonly BotBody body;
    private readonly Dictionary<NurseInteractable, List<Vector3>> spots = new();

    public BotInteraction(BotBody body) => this.body = body;

    /// <summary>Where the crosshair should point to hit this interactable.</summary>
    public static Vector3 AimPoint(NurseInteractable target)
    {
        Collider[] colliders = target.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled).ToArray();
        if (colliders.Length == 0)
            return target.transform.position;

        Bounds b = colliders[0].bounds;
        foreach (Collider c in colliders) b.Encapsulate(c.bounds);
        return b.center;
    }

    /// <summary>Standing spots from which a player could use the target, nearest walk first.</summary>
    public IReadOnlyList<Vector3> StandingSpots(NurseInteractable target)
    {
        if (!spots.TryGetValue(target, out List<Vector3> list))
        {
            list = FindSpots(target);
            spots[target] = list;
        }
        return list.OrderBy(p => BotNavigator.PathLength(body.Position, p)).ToList();
    }

    private List<Vector3> FindSpots(NurseInteractable target)
    {
        var result = new List<Vector3>();
        Vector3 aim = AimPoint(target);
        float eyeHeight = body.Eye.y - body.Position.y;
        foreach (float radius in ApproachRadii)
            for (int i = 0; i < ApproachDirections; i++)
            {
                float angle = i * Mathf.PI * 2f / ApproachDirections;
                Vector3 probe = aim + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(probe.x, body.Position.y, probe.z), out var hit, 0.2f, UnityEngine.AI.NavMesh.AllAreas))
                    continue;

                Vector3 feet = hit.position;
                Vector3 bottom = feet + Vector3.up * (CapsuleRadius + 0.05f);
                Vector3 top = feet + Vector3.up * (CapsuleHeight - CapsuleRadius);
                if (Physics.CheckCapsule(bottom, top, CapsuleRadius, ~0, QueryTriggerInteraction.Ignore))
                    continue; // something (e.g. furniture not in the NavMesh) stands there

                Vector3 eye = feet + Vector3.up * eyeHeight;
                Vector3 dir = aim - eye;
                if (dir.magnitude > body.Controller.interactDistance)
                    continue;
                if (!Physics.Raycast(eye, dir.normalized, out RaycastHit view, body.Controller.interactDistance, body.Controller.interactMask, QueryTriggerInteraction.Ignore) ||
                    view.collider.GetComponentInParent<NurseInteractable>() != target)
                    continue;

                result.Add(feet);
            }
        return result;
    }

    /// <summary>Aims at the target this frame; presses E once the crosshair is on it. True when E was pressed.</summary>
    public bool AimAndPress(NurseInteractable target)
    {
        body.Input.Forward = false;
        body.Input.Sprint = false;
        body.TurnTowards(AimPoint(target), includePitch: true);
        if (body.LookedAt() == target)
        {
            body.Input.TapInteract();
            return true;
        }
        return false;
    }
}

