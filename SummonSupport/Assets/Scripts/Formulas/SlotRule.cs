using UnityEngine;

/// <summary>Decides which abilities the player, and perhaps their minions, may have slotted. A player can have only one such rule.</summary>
public abstract class SlotRule : Formula_SO
{
    // Fewer abilities to use than this would leave the player with next to nothing to do.
    private const int FewestAbilities = 2;

    protected override bool Excludes(Formula_SO other) => other is SlotRule || base.Excludes(other);

    public override bool AllowsSlot(OwnedFormula owned, LivingBeing being, Ability ability, out string reason)
    {
        bool allowed = Allows(being, ability);
        reason = allowed ? null : $"{ability.Name} can't be slotted: your Formula {Title} forbids it.";
        return allowed;
    }

    protected abstract bool Allows(LivingBeing being, Ability ability);

    /// <summary>Whether the player knows abilities enough that they could still slot.</summary>
    protected bool LeavesEnough(PlayerStats player) =>
        player.abilityHandler.Abilities.FindAll(ability => ability != null && ability is not DashAbility && Allows(player, ability)).Count >= FewestAbilities;

    /// <summary>Whether the ability, or each part of a combined one, is for allies (or, if not, for enemies).</summary>
    protected static bool IsOnly(AbilityTypeTag tag, Ability ability) =>
        ability is CombinedAbility combo ? IsOnly(tag, combo.First) && IsOnly(tag, combo.Second) : ability.AbilityTypeTag == tag;
}
