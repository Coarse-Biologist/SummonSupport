using UnityEngine;

/// <summary>
/// A place the tutorial points the player to (Tutorial_SO.Step.marker): while its step is open it glows softly, a
/// slow warm pulse of light, so the place stands out without a sign or an arrow. A Reach step ends when the player
/// comes within <see cref="Reach"/> of it.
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

    [Header("Glow")]
    [SerializeField] private Color color = new(1f, 0.78f, 0.45f);
    [Tooltip("Height of the light above the marker, in metres.")]
    [SerializeField] private float height = 1.2f;
    [SerializeField, Min(0.5f)] private float range = 4.5f;
    [SerializeField, Min(0)] private float minIntensity = 0.4f;
    [SerializeField, Min(0)] private float maxIntensity = 2.2f;
    [Tooltip("Seconds per pulse.")]
    [SerializeField, Min(0.1f)] private float pulseSeconds = 2.2f;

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
