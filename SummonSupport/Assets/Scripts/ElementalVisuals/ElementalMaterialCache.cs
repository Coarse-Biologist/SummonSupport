using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared, quantized material variants for elemental tinting.
/// Every creature with the same (source material, element, strength step, color sample) uses the
/// same Material object, so tinting never leaks per-creature material copies and the SRP batcher
/// can still batch them.
///
/// Shader contract for <see cref="ElementalModel.TintMode.Blend"/> slots (the reference names matter):
/// _ElementColor (Color), _ElementBlend (Float 0..1), _ElementEmission (Float), and optionally
/// _RampMap (Texture2D): the element's gradient as a 1-pixel-high strip, which a shader can look up with a
/// baked noise texture (SummonSupport/ElementalNoiseTint). The shader decides *where* the color appears,
/// typically by comparing a mask or noise texture against _ElementBlend.
/// </summary>
public static class ElementalMaterialCache
{
    public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    public static readonly int ColorId = Shader.PropertyToID("_Color");
    public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    public static readonly int ElementColorId = Shader.PropertyToID("_ElementColor");
    public static readonly int ElementBlendId = Shader.PropertyToID("_ElementBlend");
    public static readonly int ElementEmissionId = Shader.PropertyToID("_ElementEmission");
    public static readonly int RampMapId = Shader.PropertyToID("_RampMap");

    /// <summary>Pass as the color index for the profile's primary color instead of a gradient sample.</summary>
    public const int PrimaryColorIndex = -1;
    private const int RampWidth = 64;

    private readonly struct Key : System.IEquatable<Key>
    {
        private readonly int source, profile, step, color;
        private readonly ElementalModel.TintMode mode;

        public Key(Material source, ElementalVisualProfile profile, int step, int color, ElementalModel.TintMode mode)
        {
            this.source = source.GetInstanceID();
            this.profile = profile.GetInstanceID();
            this.step = step;
            this.color = color;
            this.mode = mode;
        }

        public bool Equals(Key o) => source == o.source && profile == o.profile && step == o.step && color == o.color && mode == o.mode;
        public override bool Equals(object obj) => obj is Key k && Equals(k);
        public override int GetHashCode() => System.HashCode.Combine(source, profile, step, color, (int)mode);
    }

    private static readonly Dictionary<Key, Material> cache = new();
    private static readonly Dictionary<ElementalVisualProfile, Texture2D> ramps = new();

    /// <param name="source">Template (Replace) or the slot's original material (Blend).</param>
    /// <param name="strength">Already quantized slot strength, 0..1.</param>
    public static Material Get(Material source, ElementalVisualProfile profile, ElementalModel.TintMode mode,
                               float strength, int steps, int colorIndex, int colorCount)
    {
        int step = Mathf.Clamp(Mathf.RoundToInt(strength * steps), 0, steps);
        bool usesRamp = mode == ElementalModel.TintMode.Blend && source.HasProperty(RampMapId);
        // Slots whose look doesn't depend on the color sample share one variant instead of one per sample.
        if (!profile.UseColorVariation || usesRamp) colorIndex = PrimaryColorIndex;
        Key key = new(source, profile, step, colorIndex, mode);

        // Null check covers materials destroyed by a scene unload / domain-reload-disabled play mode.
        if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;

        float quantized = step / (float)steps;
        Color color = profile.GetColorSample(colorIndex, colorCount);
        float emission = Mathf.Lerp(profile.MinEmission, profile.MaxEmission, quantized);

        Material variant = new(source)
        {
            name = $"ElementalIndicator_{profile.Element}_{mode}_{step}_{colorIndex}",
            hideFlags = HideFlags.DontSave,
        };

        if (mode == ElementalModel.TintMode.Replace)
        {
            if (variant.HasProperty(BaseColorId)) variant.SetColor(BaseColorId, color);
            else if (variant.HasProperty(ColorId)) variant.SetColor(ColorId, color);
            if (variant.HasProperty(EmissionColorId))
            {
                variant.SetColor(EmissionColorId, color * emission);
                variant.EnableKeyword("_EMISSION");
                variant.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
        else
        {
            if (!variant.HasProperty(ElementBlendId))
                Debug.LogWarning($"Material '{source.name}' is used as a Blend tint slot but its shader has no _ElementBlend property.", source);
            variant.SetColor(ElementColorId, color);
            if (usesRamp) variant.SetTexture(RampMapId, GetRamp(profile));
            variant.SetFloat(ElementBlendId, quantized);
            variant.SetFloat(ElementEmissionId, emission);
        }

        cache[key] = variant;
        return variant;
    }

    /// <summary>The profile's gradient (or its primary color) as a ramp texture, made once per profile.</summary>
    public static Texture2D GetRamp(ElementalVisualProfile profile)
    {
        if (ramps.TryGetValue(profile, out Texture2D ramp) && ramp != null) return ramp;

        ramp = new Texture2D(RampWidth, 1, TextureFormat.RGBA32, false)
        {
            name = $"ElementalRamp_{profile.Element}",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color32[RampWidth];
        bool gradient = profile.UseColorVariation && profile.ColorVariation != null;
        for (int x = 0; x < RampWidth; x++)
            pixels[x] = gradient ? profile.ColorVariation.Evaluate(x / (RampWidth - 1f)) : profile.PrimaryColor;
        ramp.SetPixels32(pixels);
        ramp.Apply(false, true);
        ramps[profile] = ramp;
        return ramp;
    }

    /// <summary>Destroys all cached variants and ramps. Only call when no creature is using them (e.g. on returning to the menu).</summary>
    public static void Clear()
    {
        foreach (Material m in cache.Values)
            if (m != null) Object.Destroy(m);
        foreach (Texture2D t in ramps.Values)
            if (t != null) Object.Destroy(t);
        cache.Clear();
        ramps.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cache.Clear();
        ramps.Clear();
    }
}
