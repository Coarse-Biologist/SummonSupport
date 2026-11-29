using System.Collections.Generic;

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

    /// <summary>Extra copies (projectiles, swings, targets...), never negative.</summary>
    public int ExtraCount => Number > 0 ? Number : 0;
    /// <summary>The Size mod, never negative.</summary>
    public int SizeBonus => Size > 0 ? Size : 0;
    /// <summary>The Speed mod, never negative.</summary>
    public int SpeedBonus => Speed > 0 ? Speed : 0;
}
