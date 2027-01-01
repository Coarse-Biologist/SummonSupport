using UnityEngine;

/// <summary>One crafting potential does several times as much for the player's minions, the others less. One asset for each; a player can have only one.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Craft Focus")]
public class CraftFocus : Formula_SO
{
    [SerializeField] private CraftingPotential focus;
    [SerializeField, Range(0, 1), Tooltip("The share of what the other two do that is lost.")] private float othersLost = 0.5f;

    protected override bool Excludes(Formula_SO other) => other is CraftFocus || base.Excludes(other);

    // The amount is what it is multiplied by.
    public override float CraftYieldBonus(OwnedFormula owned, CraftingPotential potential) => potential == focus ? owned.Amount - 1f : -othersLost;
}
