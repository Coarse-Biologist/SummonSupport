using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tuning for the Ability VFX kit. The kit loads the asset named "AbilityVfxSettings" from a Resources folder
/// (Assets/AbilityVFX/Resources/AbilityVfxSettings.asset); without one it runs on these defaults.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/VFX/Ability VFX Settings", fileName = "AbilityVfxSettings")]
public class AbilityVfxSettings : ScriptableObject
{
    [Serializable]
    public struct PaletteOverride
    {
        public Element Element;
        public ElementPalette Palette;
    }

    [Header("Shader")]
    [Tooltip("SummonSupport/PixelVFX. Referenced here so builds include it.")]
    public Shader PixelShader;

    [Header("Layers")]
    public bool CastEffects = true;
    public bool ProjectileEffects = true;
    public bool ImpactEffects = true;
    public bool AreaEffects = true;

    [Header("Feel")]
    [Tooltip("One short point light per impact. Lights are pooled and capped by MaxImpactLights.")]
    public bool ImpactLights = true;
    [Range(0, 8)] public int MaxImpactLights = 4;
    [Tooltip("Small camera shake when the local player's damaging ability hits something.")]
    public bool CameraShake = true;
    [Range(0f, 2f)] public float CameraShakeAmplitude = 0.35f;

    [Header("Minion command marker")]
    [Tooltip("Rings close in on the spot or creature the local player sends their minions to.")]
    public bool CommandMarker = true;
    [ColorUsage(false)] public Color CommandMarkerColor = new(1f, 0.82f, 0.2f);
    [Tooltip("How strongly it glows.")] [Range(0.05f, 2f)] public float CommandMarkerGlow = 0.45f;
    [Tooltip("From this affinity in the player's strongest element, two of its three rings take colours of that element's gradient.")]
    [Min(0)] public float CommandMarkerAffinity = 20f;
    [Tooltip("How far outside what they mark the rings start, in metres.")]
    [Range(0.2f, 5f)] public float CommandMarkerDistance = 1f;

    [Header("Budget")]
    [Tooltip("Scales every particle count in the kit (0.5 for low-end machines).")]
    [Range(0.25f, 2f)] public float ParticleCountScale = 1f;
    [Tooltip("Ticking sources (beams, auras) show at most one impact per target this often.")]
    [Range(0f, 1f)] public float ImpactThrottleSeconds = 0.3f;
    [Tooltip("At most this many new impact effects start per frame; extra ones are skipped.")]
    [Range(1, 32)] public int MaxImpactsPerFrame = 6;
    [Tooltip("Live instances per effect kind; past it, the oldest instance is recycled.")]
    [Range(4, 128)] public int MaxInstancesPerKind = 32;

    [Header("Palettes")]
    [Tooltip("Replace an element's built-in palette (ElementPalette.Default).")]
    public List<PaletteOverride> PaletteOverrides = new();
    public bool OverrideHealPalette;
    public ElementPalette HealPalette = ElementPalette.Heal;
    public bool OverridePowerPalette;
    public ElementPalette PowerPalette = ElementPalette.Power;

    public ElementPalette GetPalette(Element element)
    {
        foreach (PaletteOverride entry in PaletteOverrides)
            if (entry.Element == element) return entry.Palette;
        return ElementPalette.Default(element);
    }

    public ElementPalette GetHealPalette() => OverrideHealPalette ? HealPalette : ElementPalette.Heal;

    public ElementPalette GetPowerPalette() => OverridePowerPalette ? PowerPalette : ElementPalette.Power;
}
