using System;
using System.Collections.Generic;
using UnityEngine;

public static class ColorChanger
{


    private static ParticleSystem BleedEffect;
    private static GradientLibraryAsset colorGradientLibrary;
    private static bool ready = false;
    /// <summary>Each element's color. Also used to fill new ElementalVisualProfiles (Tools > Elemental Visuals).</summary>
    public static readonly IReadOnlyDictionary<Element, Color> DefaultElementColors = new Dictionary<Element, Color>
    {
        { Element.Cold, Color.softBlue },
        { Element.Water, Color.aquamarine },
        { Element.Plant, Color.forestGreen },
        { Element.Bacteria, Color.yellowGreen },
        { Element.Poison, Color.oliveDrab },
        { Element.Virus, Color.limeGreen },
        { Element.Acid, Color.chartreuse },
        { Element.Heat, Color.orangeRed },
        { Element.Radiation, Color.orange },
        { Element.Electricity, Color.yellow },
        { Element.Psychic, Color.purple },
        { Element.Earth, Color.saddleBrown },
        { Element.Fungi, Color.slateGray },
        { Element.Air, Color.lightGray },
        { Element.Light, Color.lightGoldenRodYellow },
    };
    public static Material[] GlowMaterials;


    public static void Setup(ParticleSystem bE, GradientLibraryAsset cGL, Material[] glowMaterials)
    {
        BleedEffect = bE;
        colorGradientLibrary = cGL;
        GlowMaterials = glowMaterials;
        ready = true;
    }

    public static void ChangeParticleSystemColor(LivingBeing livingBeing, ParticleSystem particleSystem)
    {
        Element strongestElement = livingBeing.GetHighestAffinity(out float value);
        if (livingBeing.GetBaseAffinity(strongestElement) > 0)
        {
            var colorGradient = colorGradientLibrary.GetGradientByElement(strongestElement);
            SetparticleSystemGradient(particleSystem, colorGradient);
        }
    }
    public static void ChangeParticleSystemColor(Element element, ParticleSystem particleSystem)
    {
        var colorGradient = colorGradientLibrary.GetGradientByElement(element);
        SetparticleSystemGradient(particleSystem, colorGradient);
    }

    private static void SetparticleSystemGradient(ParticleSystem ps, Gradient colorGradient)
    {
        var main = ps.main;                 // get a copy of the main module
        main.startColor = Color.white;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(colorGradient);
    }

    public static Color GetColorFromElementDict(Element element)
    {
        if (DefaultElementColors.TryGetValue(element, out Color color)) return color;
        if (element != Element.None) Debug.LogWarning($"No color registered for element {element}.");
        return Color.white;
    }
    public static Color GetRandomColorFromElementGradient(Element element)
    {
        Gradient elementalGradient = colorGradientLibrary != null ? colorGradientLibrary.GetGradientByElement(element) : null;
        if (elementalGradient == null) return GetColorFromElementDict(element);
        return elementalGradient.Evaluate(UnityEngine.Random.value);
    }
    public static Material SetMaterialColor(Material mat, Color color)
    {
        mat.SetColor(EmissionColorId, color);
        // Make sure the shader's emission keyword is enabled
        mat.EnableKeyword("_EMISSION");
        return mat;
    }

    #region Cached element materials
    // Materials are created once per element (and per gradient sample) instead of on every call.
    // Previously every projectile shot / creature spawn allocated new Materials that were never destroyed.
    private const int GradientSamples = 4;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly Dictionary<(Element, int), Material> elementMaterialCache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => elementMaterialCache.Clear();

    /// <summary>Which of the four glow materials (SetupManager.GlowMaterials) an element uses.</summary>
    public static int GetGlowGroup(Element element)
    {
        switch (element)
        {
            case Element.Light: case Element.Electricity: case Element.Radiation: return 0;
            case Element.Heat: case Element.Psychic: return 1;
            case Element.Cold: case Element.Water: case Element.Acid: return 2;
            default: return 3;
        }
    }

    private static Material GetGlowTemplate(Element element)
    {
        if (GlowMaterials == null || GlowMaterials.Length != 4)
            throw new Exception("There are no glow materials to be assigned to minions.");
        return GlowMaterials[GetGlowGroup(element)];
    }

    /// <param name="variant">-1 for the element's base color, 0..3 for a gradient sample.</param>
    private static Material GetElementMaterial(Element element, int variant = -1)
    {
        if (elementMaterialCache.TryGetValue((element, variant), out Material cached) && cached != null) return cached;

        Color color = GetColorFromElementDict(element);
        Gradient gradient = colorGradientLibrary != null ? colorGradientLibrary.GetGradientByElement(element) : null;
        if (variant >= 0 && gradient != null) color = gradient.Evaluate(variant / (float)(GradientSamples - 1));

        // Named "ElementalIndicator..." so the name-based slot detection below still finds it on later calls.
        Material mat = new(GetGlowTemplate(element)) { name = $"ElementalIndicator_{element}_{variant}" };
        SetMaterialColor(mat, color);
        elementMaterialCache[(element, variant)] = mat;
        return mat;
    }
    #endregion

    /// <summary>Shared, cached glow material for an element. Do not modify the returned material.</summary>
    public static Material GetGlowStrengthByElement(Element element) => GetElementMaterial(element);

    public static void ChangeElementalIndicatorByAffinity(LivingBeing livingBeing)
    {
        Element element = livingBeing.GetHighestAffinity(out float value, 0);
        if (element == Element.None) return;
        Material newMaterial = GetElementMaterial(element, UnityEngine.Random.Range(0, GradientSamples));
        foreach (SkinnedMeshRenderer meshRenderer in livingBeing.GetComponentsInChildren<SkinnedMeshRenderer>())
            ReplaceIndicatorSlots(meshRenderer, newMaterial);
    }

    public static void ChangeMatByAffinity(Renderer meshRenderer, Material material)
    {
        if (meshRenderer == null)
        {
            Debug.Log("ChangeMatByAffinity was given no renderer.");
            return;
        }
        ReplaceIndicatorSlots(meshRenderer, material);
    }

    private static void ReplaceIndicatorSlots(Renderer meshRenderer, Material material)
    {
        // sharedMaterials: reading .materials would clone every material on the renderer.
        Material[] mats = meshRenderer.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.StartsWith("ElementalIndicator"))
            {
                mats[i] = material;
                changed = true;
            }
        }
        if (changed) meshRenderer.sharedMaterials = mats;
    }
}
