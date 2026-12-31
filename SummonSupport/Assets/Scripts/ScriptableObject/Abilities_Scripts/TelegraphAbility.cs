using System.Collections.Generic;
using UnityEngine;

/// <summary>Where a telegraphed attack lands.</summary>
public enum TelegraphPlacement
{
    /// <summary>Circles at the target: the first right on it, any others scattered round it.</summary>
    AtTarget,
    /// <summary>One circle round the caster (a slam).</summary>
    AroundCaster,
    /// <summary>A cone from the caster towards the target (a breath).</summary>
    ConeFromCaster,
    /// <summary>A line from the caster towards the target (a charge, a beam).</summary>
    LineFromCaster,
}

/// <summary>
/// An attack that warns before it hits: its area shows on the ground (TelegraphIndicator), fills up over WindUp seconds,
/// and then everyone the ability may affect inside it is hit. Every machine replays the cast, so every player sees the
/// warning and the hit; only the host applies the harm. Bosses fight with these (Boss asset stages), and the meteors
/// are these too: a Falling Prefab drops onto the circle as it fills up, and lands with the hit.
///
/// Like every ability, its own numbers (damage in TargetEffects, cooldown, cost, range, sizes, wind-up) are on its asset.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Telegraphed Ability")]
public class TelegraphAbility : Ability
{
    public TelegraphAbility() => CastAnimation = CastAnimation.Throw;

    public override AbilityCategory Category => category;

    [Header("Telegraphed Ability settings")]
    [Tooltip("The kind the notes teach it as; None for abilities players cannot craft (a boss's).")]
    [SerializeField] private AbilityCategory category = AbilityCategory.None;
    [field: SerializeField] public TelegraphPlacement Placement { get; private set; } = TelegraphPlacement.AtTarget;
    [field: Tooltip("Seconds between the warning showing and the hit.")]
    [field: SerializeField, Min(0.1f)] public float WindUp { get; private set; } = 1.2f;
    [field: Tooltip("Circles: their radius, in metres.")]
    [field: SerializeField, Min(0.5f)] public float Radius { get; private set; } = 3f;
    [field: Tooltip("Cones and lines: how far they reach from the caster, in metres.")]
    [field: SerializeField, Min(1f)] public float Length { get; private set; } = 12f;
    [field: Tooltip("Cones: their full width in degrees.")]
    [field: SerializeField, Range(10f, 180f)] public float Angle { get; private set; } = 60f;
    [field: Tooltip("Lines: their width in metres.")]
    [field: SerializeField, Min(0.5f)] public float Width { get; private set; } = 3f;
    [field: Tooltip("At Target: how many circles land.")]
    [field: SerializeField, Range(1, 12)] public int Count { get; private set; } = 1;
    [field: Tooltip("At Target: how far round the target the circles after the first land, in metres.")]
    [field: SerializeField, Min(0)] public float Scatter { get; private set; } = 6f;
    [field: Tooltip("At Target: seconds between one circle landing and the next.")]
    [field: SerializeField, Min(0)] public float Stagger { get; private set; } = 0.25f;

    [Header("Falling object (At Target)")]
    [field: Tooltip("What falls onto each circle, or none. Only its look: the circle does the hit.")]
    [field: SerializeField] public GameObject FallingPrefab { get; private set; }
    [field: Tooltip("Seconds the fall takes, at most the wind-up; it lands with the hit.")]
    [field: SerializeField, Min(0.1f)] public float FallSeconds { get; private set; } = 0.8f;
    [field: Tooltip("Metres above the ground it starts.")]
    [field: SerializeField, Min(1f)] public float FallHeight { get; private set; } = 14f;
    [field: Tooltip("Metres to the caster's right it starts, so it falls at an angle and in view.")]
    [field: SerializeField] public float FallSideways { get; private set; } = 8f;

    // What one mod adds, for the players' side.
    private const float RadiusPerSizeMod = 0.5f;
    private const float FallRatePerSpeedMod = 0.1f;
    private const float AimAssistRadius = 4f; // how far beside the aim line a player's target may be

    private readonly List<LivingBeing> hits = new();
    private readonly List<LivingBeing> aimedAt = new();

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        if (caster == null) return false;
        Aim aim = caster.abilityHandler.GetAim();
        Vector3 feet = caster.abilityHandler.CastSource.transform.position;
        Vector3 toTarget = aim.Point - feet;
        Color color = AbilityVfx.PaletteOf(this).Mid;
        ResolvedAbility mods = ResolvedAbility.For(this, caster);
        float radius = Radius + mods.SizeBonus * RadiusPerSizeMod;
        float windUp = WindUp / (1f + mods.SpeedBonus * FallRatePerSpeedMod);

        switch (Placement)
        {
            case TelegraphPlacement.AroundCaster:
                Warn(caster, new TelegraphArea(TelegraphShape.Circle, feet, aim.Direction, radius, 0f), color, windUp);
                break;
            case TelegraphPlacement.ConeFromCaster:
                Warn(caster, new TelegraphArea(TelegraphShape.Cone, feet, toTarget, Length, Angle), color, windUp);
                break;
            case TelegraphPlacement.LineFromCaster:
                Warn(caster, new TelegraphArea(TelegraphShape.Line, feet, toTarget, Length, Width), color, windUp);
                break;
            default:
                // With no one to aim at, nothing happened, so the cast costs nothing.
                if (!TryGetTargetPoint(caster, aim, out Vector3 targetPoint)) return false;
                // Scattered by a seed from the aim, so every machine replaying the cast puts the circles in the same places.
                System.Random scatter = new(Mathf.RoundToInt(aim.Point.x * 10f) * 73856093 ^ Mathf.RoundToInt(aim.Point.z * 10f) * 19349663);
                for (int i = 0; i < Count + mods.ExtraCount; i++)
                {
                    Vector3 center = targetPoint;
                    if (i > 0)
                    {
                        float angle = (float)scatter.NextDouble() * Mathf.PI * 2f;
                        float distance = Mathf.Sqrt((float)scatter.NextDouble()) * Scatter;
                        center += new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                    }
                    center = Targeting.GroundAt(center);
                    float landsIn = windUp + i * Stagger;
                    Warn(caster, new TelegraphArea(TelegraphShape.Circle, center, aim.Direction, radius, 0f), color, landsIn);
                    if (FallingPrefab == null) continue;
                    float fallSeconds = Mathf.Min(FallSeconds, windUp);
                    Vector3 start = center + Vector3.up * FallHeight + Vector3.Cross(Vector3.up, aim.Direction) * FallSideways;
                    FallingObject.Drop(this, FallingPrefab, start, center, landsIn - fallSeconds, fallSeconds, radius / Radius);
                }
                break;
        }
        return true;
    }

    // A creature aims at its target. A player only aims a way, so the ability picks who is nearest to it (the owner's
    // pick, on every machine). It lands where the target is now and does not follow it.
    private bool TryGetTargetPoint(LivingBeing caster, Aim aim, out Vector3 point)
    {
        point = aim.Point;
        if (caster is not PlayerStats) return true;
        TargetQuery query = TargetQuery.Line(aim, Range, AimAssistRadius, 1);
        query.Shared = true;
        Targeting.Find(caster, this, query, aimedAt);
        if (aimedAt.Count == 0) return false;
        point = aimedAt[0].transform.position;
        aimedAt.Clear();
        return true;
    }

    private void Warn(LivingBeing caster, TelegraphArea area, Color color, float seconds) =>
        TelegraphIndicator.Show(area, caster, Name, color, seconds, () => Land(caster, area));

    // The hit: everyone it may affect inside the area. Harm applies on the host only (CombatStatHandler); every machine
    // shows the impact.
    private void Land(LivingBeing caster, TelegraphArea area)
    {
        Targeting.Find(caster, this, Query(area), hits);
        if (CanAffect(caster, caster)) hits.Add(caster); // the query leaves out the caster, whom a healing one helps too
        foreach (LivingBeing target in hits)
        {
            if (!area.Covers(target.transform.position, BodyRadius(target))) continue; // the query is a little wider than a cone
            NetworkCombatant.WhenJudged(target, () => CombatStatHandler.HandleEffectPackage(this, caster, target, TargetEffects));
            AbilityVfx.PlayPrefab(OnHitEffect, target.transform.position, Quaternion.identity, target.transform, 3f);
            AbilityVfx.HitBeing(this, target, caster);
        }
        hits.Clear();

        float size = area.Shape == TelegraphShape.Circle ? area.Length : area.Length * 0.5f;
        Vector3 middle = area.Shape == TelegraphShape.Circle ? area.Origin : area.Origin + area.Direction * (area.Length * 0.5f);
        AbilityVfx.Area(this, middle + Vector3.up, size);
        AbilityVfx.Impact(this, middle + Vector3.up * 0.5f, caster, Mathf.Clamp(size / 3f, 0.75f, 3f));
    }

    // The query reaches up from the ground, so beings standing in the area are found by their bodies.
    private static TargetQuery Query(TelegraphArea area)
    {
        Vector3 origin = area.Origin + Vector3.up;
        return area.Shape switch
        {
            TelegraphShape.Cone => new TargetQuery { Origin = origin, Direction = area.Direction, Shape = TargetShape.Cone, Range = area.Length + 1f, Angle = area.Width, Order = TargetOrder.Nearest },
            TelegraphShape.Line => new TargetQuery { Origin = origin, Direction = area.Direction, Shape = TargetShape.Line, Range = area.Length, Radius = area.Width * 0.5f, Order = TargetOrder.Nearest },
            _ => TargetQuery.Sphere(origin, area.Length + 1f),
        };
    }

    private static float BodyRadius(LivingBeing being)
    {
        Collider body = being.GetComponent<Collider>();
        return body != null ? Mathf.Min(1.5f, Mathf.Max(body.bounds.extents.x, body.bounds.extents.z)) : 0.5f;
    }

    public override string DisplayAbilityInfo()
    {
        string shape = Placement switch
        {
            TelegraphPlacement.AroundCaster => $"A slam {Radius} m round the caster",
            TelegraphPlacement.ConeFromCaster => $"A {Angle} degree cone {Length} m long",
            TelegraphPlacement.LineFromCaster => $"A line {Length} m long and {Width} m wide",
            _ => Count > 1 ? $"{Count} circles of {Radius} m at the target" : $"A circle of {Radius} m at the target",
        };
        return base.DisplayAbilityInfo() + $"\n{shape}, landing {WindUp} seconds after the warning";
    }
}
