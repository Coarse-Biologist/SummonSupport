using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An ability's mod values for one caster, read once per cast. Mods are the players' (AbilityModHandler), so they
/// apply to the players' side (players, minions, guards) and never to enemies, who share the same ability assets.
/// This is the only place that rule lives.
/// </summary>
public readonly struct ResolvedAbility
{
    public readonly int Number;
    public readonly int Size;
    public readonly int Speed;
    public readonly int Duration;
    public readonly int MaxPierce;
    public readonly int MaxSplit;
    public readonly int MaxRicochet;
    public readonly int Damage;
    public readonly int DamageOverTime;
    public readonly int Heal;
    public readonly int HealOverTime;
    public readonly int Cost;
    public readonly int Cooldown;

    private ResolvedAbility(AbilityModHandler mods, Ability ability)
    {
        Number = mods.GetModAttributeByType(ability, AbilityModTypes.Number);
        Size = mods.GetModAttributeByType(ability, AbilityModTypes.Size);
        Speed = mods.GetModAttributeByType(ability, AbilityModTypes.Speed);
        Duration = mods.GetModAttributeByType(ability, AbilityModTypes.Duration);
        MaxPierce = mods.GetModAttributeByType(ability, AbilityModTypes.MaxPierce);
        MaxSplit = mods.GetModAttributeByType(ability, AbilityModTypes.MaxSplit);
        MaxRicochet = mods.GetModAttributeByType(ability, AbilityModTypes.MaxRicochet);
        Damage = mods.GetModAttributeByType(ability, AbilityModTypes.Damage);
        DamageOverTime = mods.GetModAttributeByType(ability, AbilityModTypes.DamageOverTime);
        Heal = mods.GetModAttributeByType(ability, AbilityModTypes.Heal);
        HealOverTime = mods.GetModAttributeByType(ability, AbilityModTypes.HealOverTime);
        Cost = mods.GetModAttributeByType(ability, AbilityModTypes.Cost);
        Cooldown = mods.GetModAttributeByType(ability, AbilityModTypes.Cooldown);
    }

    /// <summary>Whether the players' mods apply to this caster: everyone but enemies.</summary>
    public static bool AppliesTo(LivingBeing caster)
    {
        return AbilityModHandler.Instance != null && (caster == null || caster.CharacterTag != CharacterTag.Enemy);
    }

    /// <summary>The ability's mods for this caster; all zero for enemies, or when there are no mods.</summary>
    public static ResolvedAbility For(Ability ability, LivingBeing caster)
    {
        if (ability == null || !AppliesTo(caster)) return default;
        return new ResolvedAbility(AbilityModHandler.Instance, ability);
    }

    /// <summary>The status effects mods added to the ability, for this caster (none for enemies).</summary>
    public static List<StatusEffects> StatusEffectsFor(Ability ability, LivingBeing caster)
    {
        if (ability == null || !AppliesTo(caster)) return new List<StatusEffects>();
        return AbilityModHandler.Instance.GetModStatusEffects(ability);
    }

    /// <summary>The ability's cost, cooldown or duration with these mods. Each further upgrade does less than the one before
    /// (logarithmically; the first does about its full amount), so costs and cooldowns never reach 0 and durations don't run away.</summary>
    public float CostOf(float listed) => Lowered(listed, -Cost);
    public float CooldownOf(float listed) => Lowered(listed, -Cooldown);
    /// <param name="secondsPerPoint">For what lasts so short that a second a point would be too much.</param>
    public float DurationOf(float listed, float secondsPerPoint = 1f) => Raised(listed, Duration * secondsPerPoint);

    private static float Lowered(float listed, float by) =>
        by <= 0f || listed <= 0f ? Mathf.Max(0f, listed - by) : listed / (1f + Mathf.Log(1f + by / listed));

    private static float Raised(float listed, float by)
    {
        if (by <= 0f) return Mathf.Max(0f, listed + by);
        float scale = listed > 0f ? listed : 1f;
        return listed + scale * Mathf.Log(1f + by / scale);
    }

    /// <summary>Extra copies (projectiles, swings, targets...), never negative.</summary>
    public int ExtraCount => Number > 0 ? Number : 0;
    /// <summary>The Size mod, never negative.</summary>
    public int SizeBonus => Size > 0 ? Size : 0;
    /// <summary>The Speed mod, never negative.</summary>
    public int SpeedBonus => Speed > 0 ? Speed : 0;
}
