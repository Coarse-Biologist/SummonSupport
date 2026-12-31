using UnityEngine;
using System;
using UnityEngine.Splines;
using System.Collections.Generic;

/// <summary>
/// Hits everyone the ability is for in an area in front of the caster (or round it), at once. An enemy's winds up first:
/// its area shows on the ground (TelegraphIndicator) for EnemyMeleeWindUp seconds (balance settings), and only those
/// still in it are hit. Every machine shows that; the host decides who is hit.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Melee Ability")]
public class MeleeAbility : Ability
{
    public MeleeAbility() => CastAnimation = CastAnimation.BuffHold;

    public override AbilityCategory Category => AbilityCategory.Melee;

    [Header("Melee Ability settings")]


    [field: Tooltip("Cone shape only: the full width of the cone in degrees, centred on the caster's facing.")]
    [field: SerializeField] public float Angle { get; private set; }
    [field: SerializeField] public float Width { get; private set; }
    [field: SerializeField] public EffectSpawnLoc SpawnLocEnum { get; private set; }

    [field: SerializeField] public AreaOfEffectShape Shape { get; private set; }
    [field: SerializeField] public GameObject MeleeParticleSystem { get; protected set; }

    /// <summary>Whether the caster's melee shows where it will hit before it does (balance settings): every enemy's.</summary>
    public static bool WindsUp(LivingBeing caster) => caster.CharacterTag == CharacterTag.Enemy && BalanceSettings_SO.Current.EnemyMeleeWindUp > 0f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);
        Aim aim = casterStats.abilityHandler.GetAim();
        TargetQuery area = BuildQuery(aim, mods);

        List<LivingBeing> targets = new();
        Targeting.Find(casterStats, this, area, targets);
        // A cast shared by another machine did find someone there, if perhaps not where this one shows them.
        bool confirmed = casterStats.abilityHandler.Replaying;
        if (targets.Count == 0 && !(confirmed && WindsUp(casterStats))) return false;

        if (WindsUp(casterStats)) WindUp(casterStats, aim, mods, area);
        else Strike(casterStats, aim, mods, targets);
        return true;
    }

    // The caster stands while the area fills up, then hits whoever is in it now; frozen or stunned by then, it doesn't.
    private void WindUp(LivingBeing caster, Aim aim, ResolvedAbility mods, TargetQuery area)
    {
        float seconds = BalanceSettings_SO.Current.EnemyMeleeWindUp;
        if (NetworkSession.IsAuthority && caster.TryGetComponent(out AIStateHandler brain)) brain.StandFor(seconds);
        TelegraphIndicator.Show(ShownArea(caster, area), caster, Name, AbilityVfx.PaletteOf(this).Mid, seconds, () =>
        {
            if (caster.SE_Handler != null && !caster.SE_Handler.CanAct) return;
            AbilityVfx.Swing(this, caster);
            List<LivingBeing> targets = new();
            Targeting.Find(caster, this, area, targets);
            foreach (LivingBeing target in targets)
                NetworkCombatant.WhenJudged(target, () => Strike(caster, aim, mods, new List<LivingBeing> { target }));
        });
    }

    // The area on the ground, from under the ability spawn point.
    private static TelegraphArea ShownArea(LivingBeing caster, in TargetQuery area)
    {
        Vector3 origin = new(area.Origin.x, caster.transform.position.y, area.Origin.z);
        return area.Shape switch
        {
            TargetShape.Cone => new TelegraphArea(TelegraphShape.Cone, origin, area.Direction, area.Range, area.Angle),
            TargetShape.Box => new TelegraphArea(TelegraphShape.Line, origin, area.Direction, area.Range, area.Radius * 2f),
            _ => new TelegraphArea(TelegraphShape.Circle, origin, area.Direction, area.Range, 0f),
        };
    }

    private void Strike(LivingBeing casterStats, Aim aim, ResolvedAbility mods, List<LivingBeing> targets)
    {
        int swings = 1 + mods.ExtraCount;
        for (int swing = 0; swing < swings; swing++)
        {
            foreach (LivingBeing target in targets)
            {
                SetEffects(casterStats, target, aim, mods);
                CombatStatHandler.HandleEffectPackage(this, casterStats, target, TargetEffects);
                SpawnHitEffect(target, casterStats);
            }
        }
    }

    /// <summary>
    /// The area the swing hits, from the ability spawn point in the aim direction. Speed mods add reach, size mods add
    /// reach and width (and widen a cone by a degree each).
    /// </summary>
    private TargetQuery BuildQuery(Aim aim, ResolvedAbility mods)
    {
        TargetQuery query = new()
        {
            Origin = aim.Origin,
            Direction = aim.Direction,
            Range = Range + mods.SpeedBonus * .5f + mods.SizeBonus,
            Order = TargetOrder.Nearest,
        };
        switch (Shape)
        {
            case AreaOfEffectShape.Cone:
                query.Shape = TargetShape.Cone;
                query.Angle = Angle + mods.SizeBonus;
                break;
            case AreaOfEffectShape.Rectangle:
                query.Shape = TargetShape.Box;
                query.Radius = Width + mods.SizeBonus;
                break;
            default:
                query.Shape = TargetShape.Sphere;
                break;
        }
        return query;
    }

    private void SpawnHitEffect(LivingBeing targetLivingBeing, LivingBeing caster)
    {
        AbilityVfx.PlayPrefab(OnHitEffect, targetLivingBeing.transform.position, Quaternion.identity, targetLivingBeing.transform, 3f);
        AbilityVfx.HitBeing(this, targetLivingBeing, caster);
    }
    private void SetEffects(LivingBeing caster, LivingBeing target, Aim aim, ResolvedAbility mods)
    {
        if (MeleeParticleSystem == null) return;

        // Pooled; moves and turns with the caster like the old child instance did, sped up by speed mods.
        float simulationSpeed = 1f + mods.SpeedBonus * .1f;
        AbilityVfx.PlayPrefab(MeleeParticleSystem, GetSpawnLoc(target, aim), Quaternion.LookRotation(aim.Direction), caster.abilityHandler.CastSource.transform,
            attach: true, speed: simulationSpeed);
    }
    private Vector3 GetSpawnLoc(LivingBeing target, Aim aim)
    {
        return SpawnLocEnum == EffectSpawnLoc.TargetTransform ? target.transform.position : aim.Origin;
    }



}

