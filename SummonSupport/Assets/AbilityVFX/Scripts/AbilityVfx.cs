using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The Ability VFX kit's entry point. Gameplay code calls these one-liners at the moments an ability is cast, flies,
/// hits or covers an area; the kit picks the element palette from the ability and plays pooled pixel-art effects.
///
/// Everything here is purely visual and local: it changes no gameplay state and sends nothing over the network.
/// Online, every machine that runs (or replays) a cast calls the same hooks, so everyone sees the same effects.
/// </summary>
public static class AbilityVfx
{
    static AbilityVfxSettings settings;
    static bool settingsLoaded;

    static readonly Dictionary<long, float> lastImpact = new();
    static int impactFrame = -1;
    static int impactsThisFrame;
    static float lastShake = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        settings = null;
        settingsLoaded = false;
        lastImpact.Clear();
        impactFrame = -1;
        impactsThisFrame = 0;
        lastShake = -10f;
        lastArea.Clear();
        VfxTemplates.Reset();
    }

    public static AbilityVfxSettings Settings
    {
        get
        {
            if (!settingsLoaded)
            {
                settings = Resources.Load<AbilityVfxSettings>("AbilityVfxSettings");
                settingsLoaded = true;
            }
            return settings;
        }
    }

    static bool Enabled(System.Func<AbilityVfxSettings, bool> flag)
    {
        if (!Application.isPlaying) return false;
        AbilityVfxSettings s = Settings;
        return s == null || flag(s);
    }

    // ---------------------------------------------------------------- palettes

    /// <summary>The ability's first real element, or None.</summary>
    public static Element ElementOf(Ability ability)
    {
        if (ability == null || ability.ElementTypes == null) return Element.None;
        foreach (Element element in ability.ElementTypes)
            if (element != Element.None) return element;
        return Element.None;
    }

    /// <summary>True for abilities aimed at allies (heals, buffs): they get the healing look.</summary>
    public static bool IsHelpful(Ability ability) => ability != null && ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget;

    public static ElementPalette PaletteOf(Ability ability)
    {
        Element element = ElementOf(ability);
        AbilityVfxSettings s = Settings;
        if (element == Element.None && IsHelpful(ability))
        {
            if (ability.TargetEffects.RestoredPool() == AttributeType.CurrentPower) return PowerPalette;
            return s != null ? s.GetHealPalette() : ElementPalette.Heal;
        }
        return s != null ? s.GetPalette(element) : ElementPalette.Default(element);
    }

    static ElementPalette PowerPalette => Settings != null ? Settings.GetPowerPalette() : ElementPalette.Power;

    public static ElementPalette PaletteOf(Element element)
    {
        AbilityVfxSettings s = Settings;
        return s != null ? s.GetPalette(element) : ElementPalette.Default(element);
    }

    // ---------------------------------------------------------------- hooks

    /// <summary>
    /// A being used an ability. Players get the full cast (ground ring, motes, hand flash); minions, enemies and
    /// turrets, which cast far more often, get only the hand flash. Melee abilities add a crescent swipe, unless they wind up first.
    /// </summary>
    public static void Cast(Ability ability, LivingBeing caster, Transform spawnPoint = null)
    {
        if (ability == null || caster == null || !Enabled(s => s.CastEffects)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;

        ElementPalette palette = PaletteOf(ability);
        Transform casterTransform = caster.transform;
        Vector3 feet = casterTransform.position;
        Quaternion facing = Quaternion.Euler(0f, casterTransform.eulerAngles.y, 0f);
        bool full = caster is PlayerStats;

        VfxInstance fx = runner.Play(full ? VfxKind.Cast : VfxKind.MuzzleFlash, feet, facing, palette, 1f);
        if (fx != null && fx.Hand != null)
            fx.Hand.position = spawnPoint != null ? spawnPoint.position : feet + Vector3.up * 1.2f;

        if (ability is MeleeAbility && !MeleeAbility.WindsUp(caster)) Swing(ability, caster);
    }

    /// <summary>The crescent swipe of a melee attack, as it hits.</summary>
    public static void Swing(Ability ability, LivingBeing caster)
    {
        if (ability == null || caster == null || !Enabled(s => s.CastEffects)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        float degrees = caster.transform.eulerAngles.y;
        VfxInstance slash = runner.Play(VfxKind.Slash, caster.transform.position, Quaternion.Euler(0f, degrees, 0f), PaletteOf(ability), 1f);
        if (slash == null) return;
        // Horizontal billboards ignore the transform's rotation; turn the crescent with the particle instead.
        foreach (ParticleSystem system in slash.Systems)
        {
            var main = system.main;
            main.startRotation = degrees * Mathf.Deg2Rad;
        }
    }

    /// <summary>Adds the kit's core, trail and embers to a flying projectile. They follow it until it is destroyed.</summary>
    public static void AttachProjectile(Ability ability, Transform projectile, float scale = 1f)
    {
        if (ability == null || projectile == null || !Enabled(s => s.ProjectileEffects)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        runner.Play(VfxKind.Trail, projectile.position, Quaternion.identity, PaletteOf(ability), scale, follow: projectile);
    }

    /// <summary>Effects following <paramref name="target"/> fade out, as if it had been destroyed (see AbilityVfxRunner.Unfollow).</summary>
    public static void Unfollow(Transform target)
    {
        if (target == null || !Application.isPlaying) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner != null) runner.Unfollow(target);
    }

    /// <summary>An ability hit a being. Helpful abilities play the heal effect at its feet, others an impact at its centre.</summary>
    /// <param name="ticking">True for sources that hit repeatedly (beams, auras): throttled per target.</param>
    public static void HitBeing(Ability ability, LivingBeing target, LivingBeing caster, bool ticking = false)
    {
        if (target == null) return;
        if (ticking && Throttled(ability, target)) return;

        if (IsHelpful(ability))
        {
            Heal(ability, target.transform);
            return;
        }
        Impact(ability, CentreOf(target), caster);
    }

    /// <summary>A damaging impact at a point (a target, a wall, the ground).</summary>
    public static void Impact(Ability ability, Vector3 position, LivingBeing caster = null, float scale = 1f)
    {
        if (ability == null || !Enabled(s => s.ImpactEffects) || !UnderFrameBudget()) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;

        ElementPalette palette = PaletteOf(ability);
        runner.Play(VfxKind.Impact, position, Quaternion.identity, palette, scale);

        if (Enabled(s => s.ImpactLights))
            runner.FlashLight(position, palette.Light, 3.5f * scale, 2.5f + palette.Glow * 0.5f, 0.16f);

        if (caster != null && IsLocalPlayer(caster) && Enabled(s => s.CameraShake) && Time.time - lastShake > 0.12f)
        {
            lastShake = Time.time;
            float amplitude = Settings != null ? Settings.CameraShakeAmplitude : 0.35f;
            if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.Shake(amplitude);
        }
    }

    /// <summary>The healing / buff effect on a being.</summary>
    public static void Heal(Ability ability, Transform target)
    {
        if (target == null || !Enabled(s => s.ImpactEffects) || !UnderFrameBudget()) return;
        PlayHeal(PaletteOf(ability), target);
    }

    /// <summary>
    /// Power given back without an ability (before a storm): the healing effect in blue. It is not part of the
    /// per-frame budget, so everyone who gets power at once shows it.
    /// </summary>
    public static void PowerRestored(Transform target)
    {
        if (target == null || !Enabled(s => s.ImpactEffects)) return;
        PlayHeal(PowerPalette, target);
    }

    /// <summary>A lasting effect on a being the ability strengthens (VfxKind.Absorb: energy in
    /// the colours of the element's gradient is drawn into it; Burn: it is ablaze). Null if it isn't shown.</summary>
    public static VfxInstance Boost(Ability ability, VfxKind kind, Transform target, float seconds)
    {
        if (target == null || !Enabled(s => s.ImpactEffects)) return null;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return null;
        VfxInstance boost = runner.Play(kind, target.position, Quaternion.identity, PaletteOf(ability), 1f, follow: target);
        if (boost == null) return null;
        boost.ExpiresAt = Time.time + seconds;
        Gradient gradient = kind == VfxKind.Absorb && ability.ElementTypes.Count > 0 ? GradientOf(ability.ElementTypes[0]) : null;
        if (gradient != null) VfxTemplates.ColourAlong(boost, gradient);
        return boost;
    }

    static void PlayHeal(ElementPalette palette, Transform target)
    {
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        runner.Play(VfxKind.Heal, target.position, Quaternion.identity, palette, 1f, follow: null);
        if (Enabled(s => s.ImpactLights))
            runner.FlashLight(target.position + Vector3.up, palette.Mid, 3f, 2f, 0.25f);
    }

    /// <summary>An area opens (auras, conjured objects, placed turrets): a double ground ring scaled to the radius.</summary>
    public static void Area(Ability ability, Vector3 position, float radius)
    {
        if (ability == null || !Enabled(s => s.AreaEffects)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        // Objects spawned in the air (meteors) have no ground under them yet: no ring.
        if (!TryGroundBelow(position, out Vector3 ground)) return;
        // Abilities that spawn several copies at once (aura per target, multi-conjure) pulse once.
        if (lastArea.TryGetValue(ability, out float last) && Time.time - last < 0.15f) return;
        lastArea[ability] = Time.time;
        runner.Play(VfxKind.Area, ground, Quaternion.identity, PaletteOf(ability), Mathf.Clamp(radius, 0.5f, 12f));
    }

    /// <summary>A burst of wind on the ground, this many metres wide each way.</summary>
    public static void Gust(Ability ability, Vector3 position, float radius)
    {
        if (ability == null || !Enabled(s => s.AreaEffects)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner != null) runner.Play(VfxKind.Gust, position, Quaternion.identity, PaletteOf(ability), radius);
    }

    static readonly Dictionary<Ability, float> lastArea = new();

    /// <summary>
    /// Shows the local player where they sent their minions: rings close in on the point, flat on the surface there.
    /// </summary>
    public static void MarkCommandedPoint(LivingBeing player, Vector3 point, Vector3 normal)
    {
        const float RestRadius = 0.25f;
        PlayMarker(player, point + normal * MarkerLift, Quaternion.LookRotation(normal), RestRadius);
    }

    /// <summary>The same for a creature: the rings close in round its feet and go with it.</summary>
    public static void MarkCommandedBeing(LivingBeing player, LivingBeing being)
    {
        if (being == null) return;
        Vector3 position = being.transform.position;
        Vector3 feet = position;
        float radius = 0.5f;
        if (being.TryGetComponent(out Collider body))
        {
            Bounds bounds = body.bounds;
            feet.y = bounds.min.y;
            radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.4f, 4f);
        }
        feet.y += MarkerLift;
        PlayMarker(player, feet, Quaternion.LookRotation(Vector3.up), radius, being.transform, feet - position);
    }

    const float MarkerLift = 0.08f; // above the surface, so uneven ground doesn't swallow the rings

    static void PlayMarker(LivingBeing player, Vector3 position, Quaternion rotation, float radius, Transform follow = null, Vector3 offset = default)
    {
        if (!Enabled(s => s.CommandMarker)) return;
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        VfxInstance marker = runner.Play(VfxKind.CommandMarker, position, rotation, MarkerPalette(player), 1f, follow, endless: false, followOffset: offset);
        if (marker != null) VfxTemplates.CloseIn(marker, radius + (Settings != null ? Settings.CommandMarkerDistance : 1f), radius);
    }

    // The marker's own colour, with two colours of the gradient of the player's element once they are attuned to one.
    static ElementPalette MarkerPalette(LivingBeing player)
    {
        AbilityVfxSettings s = Settings;
        float glow = s != null ? s.CommandMarkerGlow : 0.6f; // dims the colours: the palettes' own glow only goes up from bright
        Color yellow = Dimmed(s != null ? s.CommandMarkerColor : new Color(1f, 0.82f, 0.2f), glow);
        ElementPalette palette = new(yellow, yellow, yellow, yellow, 0.5f);
        Element element = player != null ? player.GetHighestAffinity(out _, s != null ? s.CommandMarkerAffinity : 20f) : Element.None;
        Gradient gradient = GradientOf(element);
        if (gradient == null) return palette;
        palette.Accent = Dimmed(Bright(gradient.Evaluate(0.25f)), glow);
        palette.Light = Dimmed(Bright(gradient.Evaluate(0.75f)), glow);
        return palette;
    }

    static Gradient GradientOf(Element element)
    {
        GradientLibraryAsset library = SetupManager.Instance != null ? SetupManager.Instance.colorGradientLibrary : null;
        return element != Element.None && library != null ? library.GetGradientByElement(element) : null;
    }

    // Not its alpha, which would dissolve pixels.
    static Color Dimmed(Color color, float by) => new(color.r * by, color.g * by, color.b * by, 1f);

    // Glowing parts are added to what is behind them, so a gradient's dark colours would not show: same hue, but bright.
    static Color Bright(Color color)
    {
        Color.RGBToHSV(color, out float hue, out float saturation, out float value);
        return Color.HSVToRGB(hue, saturation, Mathf.Max(value, 0.9f));
    }

    /// <summary>
    /// Plays one of the abilities' own on-hit prefabs, pooled when it is made only of particle systems. Replaces the
    /// Instantiate + Destroy pairs that used to run on every hit.
    /// </summary>
    /// <param name="lifetime">Seconds before it is recycled; below 0, the prefab's particle system duration at
    /// <paramref name="speed"/> (as before).</param>
    /// <param name="attach">Move and turn with <paramref name="follow"/> as if parented to it (a melee swing), instead of only moving with it.</param>
    /// <param name="speed">Multiplies the prefab's particle simulation speed (e.g. attack speed mods).</param>
    public static void PlayPrefab(GameObject prefab, Vector3 position, Quaternion rotation, Transform follow = null, float lifetime = -1f,
        bool attach = false, float speed = 1f)
    {
        if (prefab == null) return;
        speed = Mathf.Max(0.01f, speed);
        if (lifetime < 0f)
        {
            ParticleSystem system = prefab.GetComponentInChildren<ParticleSystem>(true);
            lifetime = system != null ? system.main.duration / speed : 3f;
        }
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null)
        {
            Object.Destroy(Object.Instantiate(prefab, position, rotation, follow), lifetime);
            return;
        }
        runner.PlayLegacy(prefab, position, rotation, follow, lifetime, attach, speed);
    }

    /// <summary>Shows one impact, heal and area pulse per element in a row; for screenshots and tuning in play mode.</summary>
    public static void Showcase(Vector3 origin, Vector3 right, float spacing = 1.6f)
    {
        AbilityVfxRunner runner = AbilityVfxRunner.Instance;
        if (runner == null) return;
        int i = 0;
        foreach (Element element in System.Enum.GetValues(typeof(Element)))
        {
            Vector3 position = origin + right * (spacing * i++);
            ElementPalette palette = PaletteOf(element);
            runner.Play(VfxKind.Impact, position + Vector3.up, Quaternion.identity, palette, 1f);
            runner.Play(VfxKind.Area, position, Quaternion.identity, palette, 0.7f);
        }
        runner.Play(VfxKind.Heal, origin + right * (spacing * i), Quaternion.identity, ElementPalette.Heal, 1f);
    }

    // ---------------------------------------------------------------- helpers

    static bool UnderFrameBudget()
    {
        if (impactFrame != Time.frameCount)
        {
            impactFrame = Time.frameCount;
            impactsThisFrame = 0;
        }
        int max = Settings != null ? Settings.MaxImpactsPerFrame : 6;
        return impactsThisFrame++ < max;
    }

    static bool Throttled(Ability ability, LivingBeing target)
    {
        float interval = Settings != null ? Settings.ImpactThrottleSeconds : 0.3f;
        long key = ((long)target.GetInstanceID() << 32) ^ (uint)(ability != null ? ability.GetInstanceID() : 0);
        float now = Time.time;
        if (lastImpact.TryGetValue(key, out float last) && now - last < interval) return true;
        lastImpact[key] = now;
        if (lastImpact.Count > 512) lastImpact.Clear();
        return false;
    }

    /// <summary>The middle of a being's body.</summary>
    public static Vector3 CentreOf(LivingBeing being)
    {
        if (being.TryGetComponent(out Collider collider)) return collider.bounds.center;
        return being.transform.position + Vector3.up;
    }

    static bool TryGroundBelow(Vector3 position, out Vector3 ground)
    {
        if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            ground = hit.point;
            return true;
        }
        ground = position;
        return false;
    }

    static bool IsLocalPlayer(LivingBeing caster)
    {
        if (caster is not PlayerStats) return false;
        if (caster.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned) return networkObject.IsOwner;
        return true;
    }
}
