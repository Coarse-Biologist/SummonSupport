using UnityEngine;

/// <summary>A Formula about one status effect that the player or their minions inflict. One asset for each element, with its effect.</summary>
public abstract class StatusEffectFormula : Formula_SO
{
    [SerializeField] protected StatusEffects effect;

    // Without anyone to inflict the effect it would do nothing.
    public override bool CanOffer(PlayerStats player) => IsInflictedBy(player, effect);

    /// <summary>Whether an ability the player knows, or one their minions have slotted, causes the status effect.</summary>
    public static bool IsInflictedBy(PlayerStats player, StatusEffects effect)
    {
        if (player.abilityHandler.Abilities.Exists(ability => Inflicts(ability, player, effect))) return true;
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
            foreach (SS_Structs.SlottedAbilities slotted in minion.abilityHandler.SlottedAbilities)
                if (Inflicts(slotted.ability, minion, effect)) return true;
        return false;
    }

    private static bool Inflicts(Ability ability, LivingBeing caster, StatusEffects effect)
    {
        if (ability == null) return false;
        if (ability is CombinedAbility combo) return Inflicts(combo.First, caster, effect) || Inflicts(combo.Second, caster, effect);
        return ability.TargetEffects.StatusEffects.Contains(effect) || ResolvedAbility.StatusEffectsFor(ability, caster).Contains(effect);
    }
}
