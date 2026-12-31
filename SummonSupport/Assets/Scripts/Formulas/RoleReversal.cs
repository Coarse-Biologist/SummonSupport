using UnityEngine;

/// <summary>
/// The player fights and their minions support: the player can slot only abilities for enemies, and their minions only those
/// for allies. The minions heal better, and any with a free slot has a healing ability in it that costs them no power.
/// </summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Role Reversal")]
public class RoleReversal : SlotRule
{
    [SerializeField] private Ability healingAbility;

    public override bool CanOffer(PlayerStats player) => LeavesEnough(player) && AlchemyHandler.Instance.activeMinions.Count > 0;

    protected override bool Allows(LivingBeing being, Ability ability) =>
        IsOnly(being is PlayerStats ? AbilityTypeTag.DebuffsTarget : AbilityTypeTag.BuffsTarget, ability);

    public override float HealingBonus(OwnedFormula owned, LivingBeing healer, Ability ability) => healer is MinionStats ? owned.Share : 0f;
    public override float CastDiscount(OwnedFormula owned, LivingBeing caster, Ability ability) => caster is MinionStats && ability == healingAbility ? 1f : 0f;

    public override void UpdateAbilities(OwnedFormula owned)
    {
        foreach (MinionStats minion in owned.StandingMinions())
        {
            if (minion.abilityHandler is not CreatureAbilityHandler handler || handler.GetSlotOf(healingAbility) >= 0) continue;
            for (int slot = 0; slot < handler.MaxAbilitySlots; slot++)
            {
                if (handler.GetAbilityInSlot(slot) != null) continue;
                handler.SlotAbility(healingAbility, slot, out _);
                break;
            }
        }
    }
}
