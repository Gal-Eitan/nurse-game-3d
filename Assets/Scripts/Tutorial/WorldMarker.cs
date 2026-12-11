using UnityEngine;

/// <summary>
/// Floating, camera-facing marker above a point of interest (3D replacement for the 2D TutorialArrow,
/// whose screen-plane rotation only works top-down). TutorialManager shows/hides it via SetActive.
/// </summary>
public class WorldMarker : MonoBehaviour
{
    [SerializeField, Min(0f)] private float bobAmplitude = 0.12f;
    [SerializeField, Min(0f)] private float bobSpeed = 3f;
    [SerializeField] private bool faceCamera = true;

    private Vector3 basePosition;
    private Camera cachedCamera;

    private void OnEnable()
    {
        basePosition = transform.localPosition;
    }

    private void OnDisable()
    {
        transform.localPosition = basePosition;
    }

    private void LateUpdate()
    {
        transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmplitude);

        if (!faceCamera)
            return;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        if (cachedCamera != null)
            transform.rotation = cachedCamera.transform.rotation;
    }
}
