using UnityEngine;

/// <summary>
/// A gradient as a ramp texture, one pixel high, for a shader to look colours up in: the elements' gradients on
/// creatures (ElementalMaterialCache, SummonSupport/ElementalNoiseTint) and the ground's gradients
/// (SummonSupport/GradientGround). Not an asset: whoever makes one destroys it.
/// </summary>
public static class GradientRamp
{
    private const int Width = 64;

    /// <summary>A new ramp of <paramref name="gradient"/>; null shows <paramref name="fallback"/> all along.</summary>
    public static Texture2D Create(string name, Gradient gradient, Color fallback)
    {
        Texture2D ramp = new(Width, 1, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        Fill(ramp, gradient, fallback);
        return ramp;
    }

    /// <summary>Writes <paramref name="gradient"/> into a ramp again, e.g. after it was edited in the inspector.</summary>
    public static void Fill(Texture2D ramp, Gradient gradient, Color fallback)
    {
        Color32[] pixels = new Color32[ramp.width];
        for (int x = 0; x < pixels.Length; x++)
            pixels[x] = gradient != null ? gradient.Evaluate(x / (pixels.Length - 1f)) : fallback;
        ramp.SetPixels32(pixels);
        ramp.Apply(false);
    }

    /// <summary>Destroys a ramp, in play mode or in the editor.</summary>
    public static void Destroy(Texture2D ramp)
    {
        if (ramp == null) return;
        if (Application.isPlaying) Object.Destroy(ramp);
        else Object.DestroyImmediate(ramp);
    }
}
