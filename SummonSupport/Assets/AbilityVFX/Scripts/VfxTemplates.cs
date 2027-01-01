using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The effects the kit can play. Each kind is one pooled template built by <see cref="VfxTemplates"/>.</summary>
public enum VfxKind
{
    Cast,           // ground ring + rising motes at the caster's feet, flash at the hand
    MuzzleFlash,    // just the hand flash (minions, turrets, enemies: they cast often)
    Trail,          // follows a projectile: pulsing core, pixel trail, embers
    Impact,         // flash, shock ring, sparks, debris
    Heal,           // rising crosses, soft ring, sparkles
    Area,           // expanding double ground ring and dust (auras, placements); scaled to the radius
    Slash,          // crescent swipe in front of the caster (melee)
    Absorb,         // streaks, sparks and rings of energy drawn into a being, until it is stopped
    CommandMarker,  // rings closing in on what a minion was sent to; moves with its root, facing along its forward
    Burn,           // flames rising from a being, until it is stopped
    Gust,           // a burst of wind along the ground and up in a whirl; scaled to the radius
}

/// <summary>Which palette colour a particle system takes when an instance is played.</summary>
public enum VfxTone { Dark, Mid, Light, Accent, MidAccent }

/// <summary>A pooled effect: a root object with a few particle systems, coloured per play.</summary>
public class VfxInstance
{
    public VfxKind Kind;
    public GameObject Root;
    public ParticleSystem[] Systems;
    public ParticleSystemRenderer[] Renderers;
    public Material[] BaseMaterials;
    public VfxTone[] Tones;
    public bool[] Glows;
    public float BaseLifetime;      // seconds from Play until every particle is dead
    public Transform Hand;          // optional child placed at the casting hand

    // Runtime state, owned by AbilityVfxRunner.
    public bool Active;
    public float ExpiresAt;
    public float StartedAt;
    public Transform Follow;
    public Vector3 FollowOffset;
    public bool Stopped;
    public float Linger;
}

/// <summary>
/// Builds the kit's effect templates in code. Nothing here is a prefab, so every number is reviewable in one place
/// and tweaking an effect is a code change. Particle counts are small on purpose (see README performance notes).
/// </summary>
public static class VfxTemplates
{
    // Shape ids of SS_PixelVFX.shader.
    const float Orb = 0, Ring = 1, Spark = 2, Star = 3, Crescent = 4, Square = 5, Plus = 6;

    static readonly Dictionary<string, Material> materials = new();
    static Shader shader;

    public static void Reset()
    {
        materials.Clear();
        glowVariants.Clear();
        shader = null;
    }

    static Shader GetShader()
    {
        if (shader != null) return shader;
        AbilityVfxSettings settings = AbilityVfx.Settings;
        shader = settings != null && settings.PixelShader != null ? settings.PixelShader : Shader.Find("SummonSupport/PixelVFX");
        if (shader == null) Debug.LogError("Ability VFX: shader SummonSupport/PixelVFX not found. Assign it in AbilityVfxSettings.");
        return shader;
    }

    /// <summary>Shared materials: one per (shape, pixel count, blend), created once and reused by every instance.</summary>
    static Material GetMaterial(float shape, float pixels, bool additive, float thickness = 0.2f, float whiteness = 0.35f)
    {
        string key = $"{shape}_{pixels}_{additive}_{thickness}_{whiteness}";
        if (materials.TryGetValue(key, out Material cached) && cached != null) return cached;

        Material material = new(GetShader())
        {
            name = $"PixelVFX_{key}",
            hideFlags = HideFlags.DontSave,
            renderQueue = (int)RenderQueue.Transparent,
        };
        material.SetFloat("_Shape", shape);
        material.SetFloat("_Pixels", pixels);
        material.SetFloat("_Bands", 3);
        material.SetFloat("_LightMix", whiteness);
        material.SetFloat("_Thickness", thickness);
        material.SetFloat("_Intensity", additive ? 2f : 1f);
        material.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        materials[key] = material;
        return material;
    }

    static readonly Dictionary<(Material, int), Material> glowVariants = new();

    /// <summary>
    /// The shared copy of a kit material at a given HDR intensity (quantized to 0.1), created once.
    /// </summary>
    public static Material GlowVariant(Material baseMaterial, float intensity)
    {
        if (baseMaterial == null) return null;
        int step = Mathf.RoundToInt(intensity * 10f);
        if (glowVariants.TryGetValue((baseMaterial, step), out Material cached) && cached != null) return cached;
        Material variant = new(baseMaterial)
        {
            name = $"{baseMaterial.name}_x{step / 10f:0.0}",
            hideFlags = HideFlags.DontSave,
        };
        variant.SetFloat("_Intensity", step / 10f);
        glowVariants[(baseMaterial, step)] = variant;
        return variant;
    }

    class Builder
    {
        readonly VfxInstance instance;
        readonly List<ParticleSystem> systems = new();
        readonly List<VfxTone> tones = new();
        readonly List<bool> glows = new();
        readonly float countScale;

        public Builder(VfxKind kind, Transform poolParent)
        {
            GameObject root = new($"VFX_{kind}");
            root.transform.SetParent(poolParent, false);
            root.SetActive(false);
            instance = new VfxInstance { Kind = kind, Root = root };
            countScale = AbilityVfx.Settings != null ? AbilityVfx.Settings.ParticleCountScale : 1f;
        }

        public int Count(int n) => Mathf.Max(1, Mathf.RoundToInt(n * countScale));

        public ParticleSystem Add(string name, Material material, VfxTone tone, bool glow, Transform parent = null,
            ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard)
        {
            GameObject go = new(name);
            go.transform.SetParent(parent != null ? parent : instance.Root.transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startSpeed = 0f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = false;

            // Alpha 1 -> 0 over life drives the shader's pixel dissolve; never a soft fade.
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient fade = new();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 4f;

            systems.Add(ps);
            tones.Add(tone);
            glows.Add(glow);
            return ps;
        }

        public Transform Child(string name, Vector3 localPosition)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(instance.Root.transform, false);
            t.localPosition = localPosition;
            return t;
        }

        public VfxInstance Build(float lifetime, Transform hand = null)
        {
            instance.Systems = systems.ToArray();
            instance.Renderers = new ParticleSystemRenderer[systems.Count];
            instance.BaseMaterials = new Material[systems.Count];
            for (int i = 0; i < systems.Count; i++)
            {
                instance.Renderers[i] = systems[i].GetComponent<ParticleSystemRenderer>();
                instance.BaseMaterials[i] = instance.Renderers[i].sharedMaterial;
            }
            instance.Tones = tones.ToArray();
            instance.Glows = glows.ToArray();
            instance.BaseLifetime = lifetime;
            instance.Hand = hand;
            return instance;
        }
    }

    static AnimationCurve Curve(params float[] keys)
    {
        AnimationCurve curve = new();
        for (int i = 0; i + 1 < keys.Length; i += 2) curve.AddKey(keys[i], keys[i + 1]);
        return curve;
    }

    static void Burst(ParticleSystem ps, int count, float time = 0f)
    {
        var emission = ps.emission;
        emission.enabled = true;
        emission.SetBursts(new[] { new ParticleSystem.Burst(time, (short)count) });
    }

    static void Size(ParticleSystem ps, AnimationCurve curve)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    static void Life(ParticleSystem ps, float min, float max, float size, float sizeMax = -1f, int maxParticles = 16)
    {
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(min, max);
        main.startSize = sizeMax > 0 ? new ParticleSystem.MinMaxCurve(size, sizeMax) : new ParticleSystem.MinMaxCurve(size);
        main.maxParticles = maxParticles;
    }

    public static VfxInstance Build(VfxKind kind, Transform poolParent)
    {
        Builder b = new(kind, poolParent);
        switch (kind)
        {
            case VfxKind.Cast: return BuildCast(b, full: true);
            case VfxKind.MuzzleFlash: return BuildCast(b, full: false);
            case VfxKind.Trail: return BuildTrail(b);
            case VfxKind.Impact: return BuildImpact(b);
            case VfxKind.Heal: return BuildHeal(b);
            case VfxKind.Area: return BuildArea(b);
            case VfxKind.Slash: return BuildSlash(b);
            case VfxKind.Absorb: return BuildAbsorb(b);
            case VfxKind.Burn: return BuildBurn(b);
            case VfxKind.Gust: return BuildGust(b);
            case VfxKind.CommandMarker: return BuildCommandMarker(b);
        }
        return null;
    }

    static VfxInstance BuildCast(Builder b, bool full)
    {
        Transform hand = b.Child("Hand", new Vector3(0f, 1.2f, 0f));

        ParticleSystem flash = b.Add("Flash", GetMaterial(Star, 12, true), VfxTone.Light, true, hand);
        Life(flash, 0.12f, 0.12f, full ? 1.1f : 0.8f, maxParticles: 1);
        Burst(flash, 1);
        Size(flash, Curve(0f, 0.6f, 0.3f, 1f, 1f, 0.2f));

        if (!full) return b.Build(0.2f, hand);

        ParticleSystem ring = b.Add("GroundRing", GetMaterial(Ring, 28, true, 0.14f), VfxTone.Mid, true,
            mode: ParticleSystemRenderMode.HorizontalBillboard);
        ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        Life(ring, 0.38f, 0.38f, 1f, maxParticles: 1);
        Burst(ring, 1);
        Size(ring, Curve(0f, 0.5f, 0.6f, 2.2f, 1f, 2.6f));

        ParticleSystem motes = b.Add("Motes", GetMaterial(Square, 3, true), VfxTone.MidAccent, true);
        Life(motes, 0.4f, 0.6f, 0.1f, 0.18f, maxParticles: 16);
        Burst(motes, b.Count(10));
        var shape = motes.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var velocity = motes.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(2.2f, 4f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        return b.Build(0.7f, hand);
    }

    static VfxInstance BuildTrail(Builder b)
    {
        ParticleSystem core = b.Add("Core", GetMaterial(Orb, 9, true), VfxTone.Light, true);
        var coreMain = core.main;
        coreMain.simulationSpace = ParticleSystemSimulationSpace.Local;
        coreMain.loop = true;
        Life(core, 0.12f, 0.12f, 0.6f, 0.75f, maxParticles: 6);
        var coreEmission = core.emission;
        coreEmission.rateOverTime = 30f;

        ParticleSystem trail = b.Add("Trail", GetMaterial(Spark, 6, true), VfxTone.Mid, true);
        var trailMain = trail.main;
        trailMain.loop = true;
        Life(trail, 0.22f, 0.32f, 0.3f, 0.42f, maxParticles: 24);
        var trailEmission = trail.emission;
        trailEmission.rateOverDistance = 7f * Mathf.Max(0.5f, b.Count(10) / 10f);
        Size(trail, Curve(0f, 1f, 1f, 0.2f));

        ParticleSystem embers = b.Add("Embers", GetMaterial(Square, 3, true), VfxTone.Accent, true);
        var emberMain = embers.main;
        emberMain.loop = true;
        emberMain.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        emberMain.gravityModifier = -0.15f;
        Life(embers, 0.35f, 0.55f, 0.07f, 0.13f, maxParticles: 16);
        var emberEmission = embers.emission;
        emberEmission.rateOverTime = b.Count(14);
        var shape = embers.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;

        return b.Build(0.6f);
    }

    static VfxInstance BuildImpact(Builder b)
    {
        ParticleSystem flash = b.Add("Flash", GetMaterial(Star, 12, true), VfxTone.Light, true);
        Life(flash, 0.1f, 0.1f, 1.6f, maxParticles: 1);
        Burst(flash, 1);
        Size(flash, Curve(0f, 0.7f, 0.25f, 1f, 1f, 0.3f));

        ParticleSystem ring = b.Add("ShockRing", GetMaterial(Ring, 14, true, 0.26f), VfxTone.Mid, true);
        Life(ring, 0.28f, 0.28f, 1f, maxParticles: 1);
        Burst(ring, 1);
        Size(ring, Curve(0f, 0.3f, 0.5f, 1.9f, 1f, 2.4f));

        ParticleSystem sparks = b.Add("Sparks", GetMaterial(Spark, 5, true), VfxTone.MidAccent, true,
            mode: ParticleSystemRenderMode.Stretch);
        var sparksMain = sparks.main;
        sparksMain.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
        sparksMain.gravityModifier = 1.5f;
        Life(sparks, 0.18f, 0.34f, 0.12f, 0.2f, maxParticles: 16);
        Burst(sparks, b.Count(12));
        var sparkShape = sparks.shape;
        sparkShape.enabled = true;
        sparkShape.shapeType = ParticleSystemShapeType.Sphere;
        sparkShape.radius = 0.1f;
        ParticleSystemRenderer sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.velocityScale = 0.05f;
        sparkRenderer.lengthScale = 1.5f;

        ParticleSystem debris = b.Add("Debris", GetMaterial(Square, 3, false), VfxTone.Dark, false);
        var debrisMain = debris.main;
        debrisMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        debrisMain.gravityModifier = 3f;
        Life(debris, 0.4f, 0.7f, 0.1f, 0.16f, maxParticles: 8);
        Burst(debris, b.Count(6));
        var debrisShape = debris.shape;
        debrisShape.enabled = true;
        debrisShape.shapeType = ParticleSystemShapeType.Hemisphere;
        debrisShape.radius = 0.15f;
        debrisShape.rotation = new Vector3(-90f, 0f, 0f);

        return b.Build(0.75f);
    }

    static VfxInstance BuildHeal(Builder b)
    {
        ParticleSystem crosses = b.Add("Crosses", GetMaterial(Plus, 7, true), VfxTone.Light, true);
        crosses.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        Life(crosses, 0.6f, 0.9f, 0.26f, 0.4f, maxParticles: 12);
        var emission = crosses.emission;
        emission.enabled = true;
        int perBurst = Mathf.Max(1, b.Count(3));
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)perBurst),
            new ParticleSystem.Burst(0.1f, (short)perBurst),
            new ParticleSystem.Burst(0.2f, (short)perBurst),
        });
        var shape = crosses.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.5f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var velocity = crosses.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem ring = b.Add("Ring", GetMaterial(Ring, 24, true, 0.14f), VfxTone.Mid, true,
            mode: ParticleSystemRenderMode.HorizontalBillboard);
        ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        Life(ring, 0.5f, 0.5f, 1f, maxParticles: 1);
        Burst(ring, 1);
        Size(ring, Curve(0f, 0.6f, 0.5f, 1.6f, 1f, 1.9f));

        ParticleSystem sparkles = b.Add("Sparkles", GetMaterial(Star, 9, true), VfxTone.Accent, true);
        sparkles.transform.localPosition = new Vector3(0f, 1f, 0f);
        Life(sparkles, 0.25f, 0.4f, 0.25f, 0.38f, maxParticles: 6);
        var sparkleEmission = sparkles.emission;
        sparkleEmission.enabled = true;
        sparkleEmission.SetBursts(new[] { new ParticleSystem.Burst(0.05f, (short)b.Count(4)) });
        var sparkleShape = sparkles.shape;
        sparkleShape.enabled = true;
        sparkleShape.shapeType = ParticleSystemShapeType.Sphere;
        sparkleShape.radius = 0.6f;

        return b.Build(1.15f);
    }

    static VfxInstance BuildArea(Builder b)
    {
        // Built for radius 1; the root is scaled to the area's radius when played.
        ParticleSystem outer = b.Add("OuterRing", GetMaterial(Ring, 48, true, 0.08f), VfxTone.Mid, true,
            mode: ParticleSystemRenderMode.HorizontalBillboard);
        outer.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        Life(outer, 0.55f, 0.55f, 2f, maxParticles: 1);
        Burst(outer, 1);
        Size(outer, Curve(0f, 0.15f, 0.45f, 0.9f, 1f, 1f));

        ParticleSystem inner = b.Add("InnerRing", GetMaterial(Ring, 40, true, 0.1f), VfxTone.Light, true,
            mode: ParticleSystemRenderMode.HorizontalBillboard);
        inner.transform.localPosition = new Vector3(0f, 0.07f, 0f);
        var innerMain = inner.main;
        innerMain.startDelay = 0.12f;
        Life(inner, 0.4f, 0.4f, 1.5f, maxParticles: 1);
        Burst(inner, 1);
        Size(inner, Curve(0f, 0.1f, 0.5f, 0.8f, 1f, 1f));

        ParticleSystem dust = b.Add("Dust", GetMaterial(Square, 3, false), VfxTone.Dark, false);
        dust.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        var dustMain = dust.main;
        dustMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        dustMain.gravityModifier = 0.6f;
        Life(dust, 0.35f, 0.55f, 0.08f, 0.14f, maxParticles: 16);
        Burst(dust, b.Count(14));
        var shape = dust.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        return b.Build(0.8f);
    }

    // Its colours come from an element's gradient (see ColourAlong): the first at the edge, the last in the being.
    static VfxInstance BuildAbsorb(Builder b)
    {
        const float Reach = 2.8f;
        ParticleSystem streaks = b.Add("Streaks", GetMaterial(Spark, 8, false, whiteness: 0f), VfxTone.Mid, true, mode: ParticleSystemRenderMode.Stretch);
        var streakRenderer = streaks.GetComponent<ParticleSystemRenderer>();
        streakRenderer.velocityScale = 0.12f;
        streakRenderer.lengthScale = 1.5f;
        Life(streaks, 0.5f, 0.5f, 0.14f, 0.26f, maxParticles: 50);
        DrawIn(b, streaks, Reach, 80);

        ParticleSystem motes = b.Add("Motes", GetMaterial(Square, 2, false, whiteness: 0f), VfxTone.Mid, true);
        Life(motes, 0.8f, 0.8f, 0.09f, 0.18f, maxParticles: 50);
        DrawIn(b, motes, Reach, 55);

        ParticleSystem rings = b.Add("Rings", GetMaterial(Ring, 40, false, 0.07f, whiteness: 0f), VfxTone.Mid, true);
        Life(rings, 0.7f, 0.7f, 2f * Reach, maxParticles: 3);
        Size(rings, Curve(0f, 0.85f, 0.4f, 0.55f, 1f, 0.08f));
        AtBody(rings, 2.5f);

        ParticleSystem core = b.Add("Core", GetMaterial(Orb, 9, true, whiteness: 0f), VfxTone.Mid, true);
        Life(core, 0.4f, 0.4f, 0.9f, 1.2f, maxParticles: 4);
        Size(core, Curve(0f, 0.4f, 0.7f, 1f, 1f, 0.6f));
        AtBody(core, 5f);
        return b.Build(0.8f);
    }

    // A system that runs on in the middle of a being and moves along with it.
    static void AtBody(ParticleSystem system, float perSecond)
    {
        system.transform.localPosition = new Vector3(0f, 1f, 0f);
        var main = system.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = system.emission;
        emission.rateOverTime = perSecond;
    }

    // The same, but its particles start this far away all round and spiral in, arriving as their life ends.
    static void DrawIn(Builder b, ParticleSystem system, float reach, int perSecond)
    {
        AtBody(system, b.Count(perSecond));
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = reach;
        shape.radiusThickness = 0.3f;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.radial = -(reach - 0.35f) / system.main.startLifetime.constantMax;
        velocity.orbitalY = 1.8f;
    }

    /// <summary>Gives an effect's particles the colours of a gradient over their life, instead of its palette's.</summary>
    public static void ColourAlong(VfxInstance fx, Gradient gradient)
    {
        // The alpha only dissolves pixels at the end; the gradient's own has another meaning.
        Gradient colours = new();
        colours.SetKeys(gradient.colorKeys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        foreach (ParticleSystem system in fx.Systems)
        {
            var main = system.main;
            main.startColor = Color.white;
            var overLife = system.colorOverLifetime;
            overLife.color = colours;
        }
    }

    static VfxInstance BuildBurn(Builder b)
    {
        // Few and not additive, so that they keep their colour and the being stays visible among them.
        ParticleSystem flames = b.Add("Flames", GetMaterial(Square, 2, false, whiteness: 0f), VfxTone.MidAccent, true);
        flames.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        var main = flames.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // they trail behind one who runs
        main.startSpeed = 2f;
        Life(flames, 0.45f, 0.85f, 0.1f, 0.22f, maxParticles: 30);
        var emission = flames.emission;
        emission.rateOverTime = b.Count(24);
        var shape = flames.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 4f;
        shape.radius = 0.55f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // up
        return b.Build(0.9f);
    }

    static VfxInstance BuildGust(Builder b)
    {
        // Built for radius 1, like the area.
        for (int i = 0; i < 2; i++)
        {
            ParticleSystem ring = b.Add($"Ring{i + 1}", GetMaterial(Ring, 48, true, 0.1f), i == 0 ? VfxTone.Light : VfxTone.Mid, true,
                mode: ParticleSystemRenderMode.HorizontalBillboard);
            ring.transform.localPosition = new Vector3(0f, 0.05f + 0.1f * i, 0f);
            var ringMain = ring.main;
            ringMain.startDelay = 0.08f * i;
            Life(ring, 0.35f, 0.35f, 2f, maxParticles: 1);
            Burst(ring, 1);
            Size(ring, Curve(0f, 0.15f, 0.4f, 0.85f, 1f, 1f));
        }

        ParticleSystem blast = b.Add("Blast", GetMaterial(Spark, 8, true), VfxTone.Light, true, mode: ParticleSystemRenderMode.Stretch);
        ParticleSystemRenderer blastRenderer = blast.GetComponent<ParticleSystemRenderer>();
        blastRenderer.velocityScale = 0.08f;
        blastRenderer.lengthScale = 2f;
        var blastMain = blast.main;
        blastMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
        Life(blast, 0.25f, 0.4f, 0.04f, 0.07f, maxParticles: 40);
        Burst(blast, b.Count(32));
        AlongGround(blast, 0.1f);

        ParticleSystem whirl = b.Add("Whirl", GetMaterial(Spark, 8, true), VfxTone.MidAccent, true, mode: ParticleSystemRenderMode.Stretch);
        ParticleSystemRenderer whirlRenderer = whirl.GetComponent<ParticleSystemRenderer>();
        whirlRenderer.velocityScale = 0.06f;
        whirlRenderer.lengthScale = 2f;
        Life(whirl, 0.45f, 0.7f, 0.03f, 0.06f, maxParticles: 40);
        Burst(whirl, b.Count(28));
        AlongGround(whirl, 0.3f);
        var velocity = whirl.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
        velocity.x = velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.orbitalY = new ParticleSystem.MinMaxCurve(7f, 7f);
        velocity.orbitalX = velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem dust = b.Add("Dust", GetMaterial(Square, 3, false), VfxTone.Mid, false);
        var dustMain = dust.main;
        dustMain.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
        Life(dust, 0.4f, 0.7f, 0.03f, 0.06f, maxParticles: 24);
        Burst(dust, b.Count(20));
        AlongGround(dust, 0.2f);
        return b.Build(0.8f);
    }

    // Its particles start on a circle on the ground and go outwards.
    static void AlongGround(ParticleSystem system, float radius)
    {
        system.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
    }

    /// <summary>The material for lines drawn in the kit's look (ArcLine), at the glow of a palette.</summary>
    public static Material LineMaterial => GetMaterial(Square, 12, true);

    static VfxInstance BuildCommandMarker(Builder b)
    {
        const float Life1 = 0.9f, Stagger = 0.16f;
        VfxTone[] tones = { VfxTone.Mid, VfxTone.Accent, VfxTone.Light };
        for (int i = 0; i < tones.Length; i++)
        {
            ParticleSystem ring = b.Add($"Ring{i + 1}", GetMaterial(Ring, 40, true, 0.12f, whiteness: 0.08f), tones[i], true);
            ring.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local; // flat on what it marks
            var main = ring.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startDelay = Stagger * i;
            Life(ring, Life1, Life1, 2f, maxParticles: 1); // 2 across: the size curve is the radius in metres
            Burst(ring, 1);
        }
        return b.Build(Life1 + Stagger * (tones.Length - 1) + 0.1f);
    }

    /// <summary>Has a command marker's rings close in from one radius to another, in metres, and rest there as they fade.</summary>
    public static void CloseIn(VfxInstance marker, float from, float to)
    {
        AnimationCurve curve = AnimationCurve.EaseInOut(0f, from, 0.65f, to);
        curve.AddKey(new Keyframe(1f, to, 0f, 0f));
        foreach (ParticleSystem ring in marker.Systems) Size(ring, curve);
    }

    static VfxInstance BuildSlash(Builder b)
    {
        Transform pivot = b.Child("Pivot", new Vector3(0f, 1f, 0.9f));

        ParticleSystem swipe = b.Add("Swipe", GetMaterial(Crescent, 24, true, 0.16f), VfxTone.Light, true, pivot,
            ParticleSystemRenderMode.HorizontalBillboard);
        Life(swipe, 0.18f, 0.18f, 2.2f, maxParticles: 1);
        Burst(swipe, 1);
        Size(swipe, Curve(0f, 0.75f, 0.4f, 1f, 1f, 1.1f));

        ParticleSystem echo = b.Add("Echo", GetMaterial(Crescent, 24, true, 0.12f), VfxTone.Mid, true, pivot,
            ParticleSystemRenderMode.HorizontalBillboard);
        var echoMain = echo.main;
        echoMain.startDelay = 0.04f;
        Life(echo, 0.2f, 0.2f, 2.6f, maxParticles: 1);
        Burst(echo, 1);
        Size(echo, Curve(0f, 0.8f, 1f, 1.15f));

        return b.Build(0.35f, pivot);
    }
}
