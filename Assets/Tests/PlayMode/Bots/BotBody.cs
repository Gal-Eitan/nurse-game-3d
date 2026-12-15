using UnityEngine;

/// <summary>
/// What a bot controls and senses: the nurse's body and camera, steered only through BotInput.
/// Turning is rate-limited like a quick human flick of the mouse.
/// </summary>
public class BotBody
{
    public const float MaxTurnDegreesPerSecond = 540f;

    public readonly NurseFPSController Controller;
    public readonly NurseItemCarrier Carrier;
    public readonly Transform Transform;
    public readonly Camera Camera;
    public readonly BotInput Input;

    public BotBody(NurseFPSController controller, BotInput input)
    {
        Controller = controller;
        Carrier = controller.GetComponent<NurseItemCarrier>();
        Transform = controller.transform;
        Camera = controller.playerCamera;
        Input = input;
    }

    public Vector3 Position => Transform.position;
    public Vector3 Eye => Camera.transform.position;

    /// <summary>Turns toward a heading; returns the remaining yaw error in degrees (before this frame's turn).</summary>
    public float TurnTowards(Vector3 worldPoint, bool includePitch)
    {
        Vector3 toTarget = worldPoint - Eye;
        Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
        if (flat.sqrMagnitude < 1e-6f)
            return 0f;

        float yawError = Mathf.DeltaAngle(Transform.eulerAngles.y, Quaternion.LookRotation(flat).eulerAngles.y);
        float pitchError = 0f;
        if (includePitch)
        {
            float wanted = Mathf.Atan2(toTarget.y, flat.magnitude) * Mathf.Rad2Deg;
            float current = Mathf.Asin(Mathf.Clamp(Camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitchError = wanted - current;
        }
        else
        {
            // Walking: look level so the next corner stays in view.
            pitchError = -Mathf.Asin(Mathf.Clamp(Camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        float step = MaxTurnDegreesPerSecond * Time.deltaTime;
        Input.Look(new Vector2(Mathf.Clamp(yawError, -step, step), Mathf.Clamp(pitchError, -step, step)));
        return Mathf.Abs(yawError);
    }

    /// <summary>The interactable under the crosshair within reach, exactly as the controller finds it.</summary>
    public NurseInteractable LookedAt()
    {
        Ray ray = Camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        return Physics.Raycast(ray, out RaycastHit hit, Controller.interactDistance, Controller.interactMask, QueryTriggerInteraction.Ignore)
            ? hit.collider.GetComponentInParent<NurseInteractable>()
            : null;
    }
}
