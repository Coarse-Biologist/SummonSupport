using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Strengthens all of the player's minions within Range for Duration seconds: shorter cooldowns and more attacks, speed,
/// or damage. Casting it again starts the time anew; it doesn't add up.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Empower Minions Ability")]
public class EmpowerMinionsAbility : Ability
{
    public EmpowerMinionsAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Empower settings")]
    [field: SerializeField, Range(0, 0.9f), Tooltip("How much shorter their cooldowns and the pauses between their attacks are (0.4 = 40%).")]
    public float CooldownReduction { get; private set; }
    [field: SerializeField, Min(0), Tooltip("How much faster they move (0.3 = 30%).")] public float SpeedBoost { get; private set; }
    [field: SerializeField, Min(0), Tooltip("How much more damage they deal (0.3 = 30%).")] public float DamageBoost { get; private set; }
    [field: SerializeField, Tooltip("Shown on each minion while it lasts: Absorb (energy drawn in) or Burn (flames).")] public VfxKind BoostEffect { get; private set; } = VfxKind.Absorb;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        List<MinionStats> minions = new();
        NetworkCreature.CollectMinionsOf(caster as PlayerStats, minions);
        minions.RemoveAll(minion => minion == null || minion.Dead || Vector3.Distance(minion.transform.position, caster.transform.position) > Range);
        if (minions.Count == 0) return false;

        float seconds = ResolvedAbility.For(this, caster).DurationOf(Duration);
        foreach (MinionStats minion in minions)
        {
            Empower(caster, minion, seconds);
            AbilityVfx.HitBeing(this, minion, caster);
        }
        return true;
    }

    /// <summary>Every machine: what the cast does to one minion.</summary>
    protected virtual void Empower(LivingBeing caster, MinionStats minion, float seconds)
    {
        Strengthen(minion, seconds);
        CombatStatHandler.HandleEffectPackage(this, caster, minion, TargetEffects);
    }

    /// <summary>Gives the minion the empower settings for this long: every machine shows it, the host or an offline game does it.</summary>
    public void Strengthen(MinionStats minion, float seconds)
    {
        AbilityVfx.Boost(this, BoostEffect, minion.transform, seconds);
        if (!NetworkSession.IsAuthority) return;
        StatModifiers modifiers = minion.Modifiers;
        modifiers.SetPercent(StatKey.Combat(CombatStat.AbilityCooldown), -CooldownReduction, this, seconds);
        // Pauses are divided by the attack speed, so this shortens them by the same share.
        modifiers.SetPercent(StatKey.Movement(MovementAttributes.AttackSpeed), 1f / (1f - CooldownReduction) - 1f, this, seconds);
        modifiers.SetPercent(StatKey.Movement(MovementAttributes.MovementSpeed), SpeedBoost, this, seconds);
        modifiers.SetPercent(StatKey.Combat(CombatStat.DamageDealt), DamageBoost, this, seconds);
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nYour minions within {Range} m, for {Duration} seconds:" + EmpowerInfo();

    protected virtual string EmpowerInfo()
    {
        string info = "";
        if (CooldownReduction > 0) info += $"\n{CooldownReduction * 100f:0}% shorter cooldowns";
        if (SpeedBoost > 0) info += $"\n{SpeedBoost * 100f:0}% faster";
        if (DamageBoost > 0) info += $"\n{DamageBoost * 100f:0}% more damage";
        return info;
    }
}
