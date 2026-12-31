using UnityEngine;

/// <summary>The player crafts far cheaper, and can slot no ability.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Pure Crafter")]
public class PureCrafter : SlotRule
{
    protected override bool Allows(LivingBeing being, Ability ability) => being is not PlayerStats;
    public override float CraftDiscount(OwnedFormula owned, CraftKind kind) => owned.Share;
}
