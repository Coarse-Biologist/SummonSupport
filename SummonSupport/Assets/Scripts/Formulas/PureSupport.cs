using UnityEngine;

/// <summary>The player heals far more, and can slot only abilities for allies.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Pure Support")]
public class PureSupport : SlotRule
{
    public override bool CanOffer(PlayerStats player) => LeavesEnough(player);
    protected override bool Allows(LivingBeing being, Ability ability) => being is not PlayerStats || IsOnly(AbilityTypeTag.BuffsTarget, ability);
    public override float HealingBonus(OwnedFormula owned, LivingBeing healer, Ability ability) => healer is PlayerStats or TurretStats { Placer: PlayerStats } ? owned.Share : 0f;
}
