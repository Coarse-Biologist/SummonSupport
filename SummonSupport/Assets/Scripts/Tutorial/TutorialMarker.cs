using UnityEngine;

/// <summary>
/// A place the tutorial points the player to (Tutorial_SO.Step.marker): while its step is open it glows softly, a
/// slow warm pulse of light, so the place stands out without a sign or an arrow. A Reach step ends when the player
/// comes within <see cref="Reach"/> of it, a See step when the player first has it in view.
/// </summary>
public class TutorialMarker : MonoBehaviour
{
    // The markers the default tutorial uses.
    public const string Remains = "Remains";
    public const string Bench = "Bench";
    public const string Exit = "Exit";

    [Tooltip("The name the tutorial's steps call this place by.")]
    [SerializeField] private string id = "";
    [Tooltip("How close the player must come, in metres, for a Reach step to end.")]
    [SerializeField, Min(0.5f)] private float reach = 4f;
    [Tooltip("How near the player must be, in metres, for a See step to count it as seen.")]
    [SerializeField, Min(1f)] private float seenWithin = 25f;

    [Header("Glow")]
    [SerializeField] private Color color = new(1f, 0.78f, 0.45f);
    [Tooltip("Height of the light above the marker, in metres.")]
    [SerializeField] private float height = 1.2f;
    [SerializeField, Min(0.5f)] private float range = 4.5f;
    [SerializeField, Min(0)] private float minIntensity = 0.4f;
    [SerializeField, Min(0)] private float maxIntensity = 2.2f;
    [Tooltip("Seconds per pulse.")]
    [SerializeField, Min(0.1f)] private float pulseSeconds = 2.2f;

    // How far in from the edges of the screen it must be to count as seen, as a share of the screen.
    private const float ViewMargin = 0.1f;
    private const float SightHeight = 0.5f;
    private static readonly RaycastHit[] sightHits = new RaycastHit[16];

    private Light glow;
    private float shownSince;

    public string Id => id;
    public float Reach => reach;

    private void Awake()
    {
        GameObject lightObject = new("TutorialGlow");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = Vector3.up * height;
        glow = lightObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = color;
        glow.range = range;
        glow.shadows = LightShadows.None;
        glow.enabled = false;
    }

    /// <summary>Whether the player can be within reach of it, heights aside.</summary>
    public bool IsReachedBy(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= reach * reach;
    }

    /// <summary>
    /// Whether the viewer has it in view through the camera: near enough, well on screen, and nothing solid in
    /// between but the marker's own object and the viewer.
    /// </summary>
    public bool IsSeenBy(Transform viewer, Camera camera)
    {
        Vector3 target = transform.position + Vector3.up * SightHeight;
        if ((target - viewer.position).sqrMagnitude > seenWithin * seenWithin) return false;
        Vector3 onScreen = camera.WorldToViewportPoint(target);
        if (onScreen.z <= 0f || onScreen.x < ViewMargin || onScreen.x > 1f - ViewMargin || onScreen.y < ViewMargin || onScreen.y > 1f - ViewMargin)
            return false;

        Vector3 eye = camera.transform.position;
        Vector3 toTarget = target - eye;
        int hits = Physics.RaycastNonAlloc(eye, toTarget, sightHits, toTarget.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Transform hit = sightHits[i].transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(viewer)) return false;
        }
        return true;
    }

    /// <summary>Starts or stops glowing; it fades in from dark each time it starts.</summary>
    public void SetShown(bool shown)
    {
        if (glow.enabled == shown) return;
        glow.enabled = shown;
        shownSince = Time.unscaledTime;
        glow.intensity = 0f;
    }

    private void Update()
    {
        if (!glow.enabled) return;
        float time = Time.unscaledTime - shownSince;
        float pulse = 0.5f - 0.5f * Mathf.Cos(time * Mathf.PI * 2f / pulseSeconds); // 0 at the start, so it fades in
        glow.intensity = Mathf.Lerp(minIntensity, maxIntensity, pulse) * Mathf.Clamp01(time);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position, reach);
    }
}
