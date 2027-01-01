using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Throws a bubble of acid at an enemy, which bursts on it for a share of its max health and streams back to the caster (only
/// a look). An enemy that falls within Duration seconds of the hit, whoever fells it, is dissolved and leaves twice the
/// loot (DissolveMark, LootSpawnHandler). TargetEffects' damage is the most one bubble does; the Damage mod raises that and the
/// share with it, up to UpgradedDamage. The Number mod throws at more enemies.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Dissolve Ability")]
public class DissolveAbility : Ability
{
    public DissolveAbility() => CastAnimation = CastAnimation.Throw;

    private const float BubbleSpeed = 18f; // metres per second
    private const float BubbleScale = 2.2f;
    private const int Drops = 7;
    private const float DropScale = 0.7f;
    private const float DropSeconds = 0.35f;
    private const float SecondsBetweenDrops = 0.04f;

    [field: Header("Dissolve settings")]
    [field: SerializeField, Range(0, 1), Tooltip("Share of the target's max health a bubble takes, at most TargetEffects' damage.")]
    public float HealthShare { get; private set; } = 0.1f;
    [field: SerializeField, Min(0), Tooltip("What the most damage comes near to with many Damage upgrades; each does less than the one before.")]
    public float UpgradedDamage { get; private set; } = 60f;
    [field: SerializeField, Min(0), Tooltip("Metres beside the aim the target may stand.")]
    public float AimRadius { get; private set; } = 3f;

    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && Relationships.Between(caster, target) == Relation.Hostile && target.CharacterTag != CharacterTag.Building;

    // A share of the target's health is the same whoever takes it.
    public override bool ScalesWithAffinity => false;

    public override float DamageTo(LivingBeing target, float listed, float bought)
    {
        float room = UpgradedDamage - listed;
        float most = bought > 0f && room > 0f ? listed + room * (1f - Mathf.Exp(-bought / room)) : listed;
        return Mathf.Min(most, target.GetAttribute(AttributeType.MaxHitpoints) * HealthShare * most / listed);
    }

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        Aim aim = caster.abilityHandler.GetAim();
        TargetQuery query = TargetQuery.Line(aim, Range, AimRadius, 1 + ResolvedAbility.For(this, caster).ExtraCount);
        query.RequireLineOfSight = true;
        query.SeesPastBeings = true;
        query.Shared = true;
        List<LivingBeing> targets = new();
        Targeting.Find(caster, this, query, targets);
        foreach (LivingBeing target in targets)
        {
            float distance = Vector3.Distance(aim.Origin, target.transform.position);
            FlyingDrop.Send(this, BubbleScale, aim.Origin, target, distance / BubbleSpeed, distance * 0.12f, 0f, place => Burst(caster, target, place));
        }
        return targets.Count > 0;
    }

    private void Burst(LivingBeing caster, LivingBeing target, Vector3 place)
    {
        AbilityVfx.PlayPrefab(OnHitEffect, place, Quaternion.identity, null, 3f);
        AbilityVfx.Impact(this, place, caster, 2f);
        if (caster == null) return; // left the game
        if (target != null && !target.Dead)
        {
            DissolveMark.Put(this, target, Duration); // first, for the hit may fell it
            CombatStatHandler.HandleEffectPackage(this, caster, target, TargetEffects);
        }
        for (int i = 0; i < Drops; i++)
            FlyingDrop.Send(this, DropScale, place, caster, DropSeconds, 1f, i * SecondsBetweenDrops);
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo()
        + $"\nThat is the most it does: it takes {HealthShare * 100f:0}% of the target's max health\nAn enemy that falls within {Duration} seconds drops twice the loot (not bosses)";
}
