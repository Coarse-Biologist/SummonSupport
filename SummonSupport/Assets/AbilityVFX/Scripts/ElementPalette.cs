using System;
using UnityEngine;

/// <summary>
/// A small, fixed palette for one element. The Pixel VFX shader derives its dark / light bands from whichever of these
/// colours a particle gets, so each effect stays within a handful of tones.
/// </summary>
[Serializable]
public struct ElementPalette
{
    [Tooltip("Shadows, smoke and debris.")] public Color Dark;
    [Tooltip("The element's main colour: rings, trails, sparks.")] public Color Mid;
    [Tooltip("Cores and flashes.")] public Color Light;
    [Tooltip("A second hue for sparks, so effects are not one flat colour (e.g. blue arcs on yellow lightning).")] public Color Accent;
    [Tooltip("HDR multiplier for this element's glowing parts; above ~1 they feed Bloom.")] [Range(0.5f, 6f)] public float Glow;

    public ElementPalette(Color dark, Color mid, Color light, Color accent, float glow)
    {
        Dark = dark;
        Mid = mid;
        Light = light;
        Accent = accent;
        Glow = glow;
    }

    static Color C(float r, float g, float b) => new(r, g, b, 1f);

    /// <summary>Kit palette for non-elemental helpful abilities (heals, buffs).</summary>
    public static readonly ElementPalette Heal = new(C(.10f, .45f, .20f), C(.40f, .95f, .45f), C(.95f, 1f, .75f), C(1f, .88f, .40f), 2.2f);

    /// <summary>Kit palette for power given back: the heal's look in blue.</summary>
    public static readonly ElementPalette Power = new(C(.08f, .22f, .60f), C(.25f, .55f, 1f), C(.75f, .92f, 1f), C(.40f, .85f, 1f), 2.2f);

    /// <summary>Kit palette for abilities with no element (physical).</summary>
    public static readonly ElementPalette Physical = new(C(.32f, .30f, .29f), C(.75f, .72f, .68f), C(1f, .97f, .90f), C(1f, .85f, .60f), 1.2f);

    /// <summary>The built-in palette of an element. AbilityVfxSettings can override any of them.</summary>
    public static ElementPalette Default(Element element)
    {
        switch (element)
        {
            case Element.Cold: return new(C(.10f, .25f, .55f), C(.35f, .70f, 1f), C(.85f, .97f, 1f), C(.75f, 1f, 1f), 2.2f);
            case Element.Water: return new(C(.05f, .20f, .45f), C(.15f, .55f, .90f), C(.60f, .90f, 1f), C(.40f, 1f, .90f), 1.8f);
            case Element.Earth: return new(C(.30f, .18f, .08f), C(.60f, .42f, .20f), C(.90f, .78f, .50f), C(.75f, .65f, .55f), 1.0f);
            case Element.Heat: return new(C(.55f, .08f, .02f), C(1f, .42f, .05f), C(1f, .90f, .45f), C(1f, .20f, .05f), 3.0f);
            case Element.Air: return new(C(.45f, .55f, .60f), C(.78f, .88f, .92f), C(1f, 1f, 1f), C(.70f, 1f, .95f), 1.4f);
            case Element.Electricity: return new(C(.45f, .30f, .05f), C(1f, .85f, .15f), C(1f, 1f, .80f), C(.50f, .80f, 1f), 3.2f);
            case Element.Poison: return new(C(.20f, .30f, .05f), C(.45f, .62f, .12f), C(.80f, .95f, .40f), C(.55f, .25f, .65f), 1.6f);
            case Element.Acid: return new(C(.25f, .45f, 0f), C(.60f, 1f, .10f), C(.90f, 1f, .60f), C(1f, 1f, .30f), 2.2f);
            case Element.Bacteria: return new(C(.35f, .40f, .10f), C(.70f, .80f, .25f), C(.95f, 1f, .70f), C(.90f, .70f, .30f), 1.5f);
            case Element.Fungi: return new(C(.25f, .22f, .28f), C(.55f, .50f, .60f), C(.85f, .80f, .90f), C(.60f, .90f, .70f), 1.4f);
            case Element.Plant: return new(C(.05f, .30f, .10f), C(.20f, .65f, .20f), C(.70f, 1f, .50f), C(1f, .85f, .40f), 1.6f);
            case Element.Virus: return new(C(.10f, .40f, .10f), C(.35f, .90f, .30f), C(.80f, 1f, .70f), C(.90f, .30f, .70f), 1.8f);
            case Element.Radiation: return new(C(.45f, .25f, 0f), C(1f, .60f, .05f), C(1f, .95f, .50f), C(.40f, 1f, .60f), 3.0f);
            case Element.Light: return new(C(.60f, .50f, .20f), C(1f, .92f, .60f), C(1f, 1f, 1f), C(1f, .80f, .50f), 3.0f);
            case Element.Psychic: return new(C(.25f, .05f, .40f), C(.60f, .20f, .90f), C(.95f, .70f, 1f), C(1f, .40f, .80f), 2.4f);
            default: return Physical;
        }
    }
}
