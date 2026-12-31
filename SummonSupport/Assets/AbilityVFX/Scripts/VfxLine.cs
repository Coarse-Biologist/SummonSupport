using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A glowing line in the kit's look between two points: a straight one (a tether), or a jagged one that jumps about
/// (lightning). Whoever made it moves it with <see cref="Span"/>; it lives and dies with its parent.
/// </summary>
public class VfxLine : MonoBehaviour
{
    const float SecondsPerShape = 0.06f; // a jagged line keeps its shape this long, like a frame of pixel animation
    const float MetersPerPoint = 0.6f;
    const int MaxPoints = 24;

    LineRenderer line;
    float jag;
    float nextShape;
    readonly Vector3[] points = new Vector3[MaxPoints];
    readonly Vector2[] offsets = new Vector2[MaxPoints];

    /// <param name="jag">Metres its points stray to the sides; 0 for a straight line.</param>
    public static VfxLine Create(Transform parent, ElementPalette palette, float width, float jag = 0f)
    {
        GameObject lineObject = new("VFX_Line");
        lineObject.transform.SetParent(parent, false);
        VfxLine vfxLine = lineObject.AddComponent<VfxLine>();
        vfxLine.jag = jag;
        LineRenderer renderer = vfxLine.line = lineObject.AddComponent<LineRenderer>();
        renderer.sharedMaterial = VfxTemplates.LineMaterial;
        renderer.useWorldSpace = true;
        renderer.widthMultiplier = width;
        renderer.startColor = renderer.endColor = palette.Mid;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.positionCount = 0;
        return vfxLine;
    }

    public void Span(Vector3 from, Vector3 to)
    {
        Vector3 along = to - from;
        int count = jag > 0f ? Mathf.Clamp(Mathf.CeilToInt(along.magnitude / MetersPerPoint) + 1, 2, MaxPoints) : 2;
        if (jag > 0f && Time.time >= nextShape)
        {
            nextShape = Time.time + SecondsPerShape;
            for (int i = 0; i < MaxPoints; i++) offsets[i] = Random.insideUnitCircle * jag;
        }
        Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
        for (int i = 0; i < count; i++)
        {
            points[i] = Vector3.Lerp(from, to, i / (float)(count - 1));
            if (i > 0 && i < count - 1) points[i] += side * offsets[i].x + Vector3.up * offsets[i].y;
        }
        line.positionCount = count;
        line.SetPositions(points);
    }
}
