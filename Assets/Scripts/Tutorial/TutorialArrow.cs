using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class TutorialArrow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Camera playerCamera;

    [Header("Position")]
    [SerializeField] private float heightOffset = 1.2f;

    [Range(0.05f, 0.3f)]
    [SerializeField] private float screenMargin = 0.1f;

    [Header("Animation")]
    [SerializeField] private float amplitude = 0.15f;
    [SerializeField] private float speed = 5f;
    [SerializeField] private float pulseAmount = 0.1f;

    [Header("Appearance")]
    [SerializeField] private Color arrowColor = Color.yellow;

    private Vector3 startScale;
    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.color = arrowColor;

        startScale = transform.localScale;

        if (playerCamera == null)
            playerCamera = Camera.main;

        if (target == null)
            target = transform.parent;
    }

    private void LateUpdate()
    {
        if (target == null || playerCamera == null)
            return;

        float wave = Mathf.Sin(Time.unscaledTime * speed);

        Vector3 targetPosition =
            target.position + Vector3.up * heightOffset;

        Vector3 viewportPosition =
            playerCamera.WorldToViewportPoint(targetPosition);

        bool isVisible =
            viewportPosition.z > 0 &&
            viewportPosition.x >= screenMargin &&
            viewportPosition.x <= 1f - screenMargin &&
            viewportPosition.y >= screenMargin &&
            viewportPosition.y <= 1f - screenMargin;

        if (isVisible)
        {
            ShowAboveTarget(targetPosition, wave);
        }
        else
        {
            ShowAtScreenEdge(viewportPosition, wave);
        }

        transform.localScale =
            startScale * (1f + wave * pulseAmount);
    }

    private void ShowAboveTarget(Vector3 position, float wave)
    {
        transform.position =
            position + Vector3.up * wave * amplitude;

        transform.rotation = Quaternion.Euler(0f, 0f, -90f);
    }

    private void ShowAtScreenEdge(
        Vector3 viewportPosition, float wave)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);

        Vector2 direction = new Vector2(
            viewportPosition.x,
            viewportPosition.y
        ) - center;

        float limit = 0.5f - screenMargin;

        float factor = limit / Mathf.Max(
            Mathf.Abs(direction.x),
            Mathf.Abs(direction.y),
            0.0001f
        );

        Vector2 edgePosition = center + direction * factor;

        Vector3 worldPosition =
            playerCamera.ViewportToWorldPoint(
                new Vector3(
                    edgePosition.x,
                    edgePosition.y,
                    viewportPosition.z
                )
            );

        Vector2 worldDirection =
            (Vector2)(target.position - worldPosition);

        worldDirection.Normalize();

        transform.position = worldPosition +
            (Vector3)worldDirection * wave * amplitude;

        float angle = Mathf.Atan2(
            worldDirection.y,
            worldDirection.x
        ) * Mathf.Rad2Deg;

        // Assumes the original sprite points downwards.
        transform.rotation =
    Quaternion.Euler(0f, 0f, angle);
    }
}