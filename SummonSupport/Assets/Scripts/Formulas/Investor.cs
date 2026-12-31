using UnityEngine;

/// <summary>When a storm ends, the player gains a share of the core power they hold.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Investor")]
public class Investor : Formula_SO
{
    public override void OnStormEnded(OwnedFormula owned)
    {
        if (!owned.IsLocal) return; // each player's inventory is on their own machine
        int gained = Mathf.RoundToInt(AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower) * owned.Share);
        if (gained <= 0) return;
        AlchemyInventory.Local.AlterCraftingPotential(CraftingPotential.CorePower, gained);
        if (FloatingInfoHandler.Instance != null) FloatingInfoHandler.Instance.DisplayGoldenLetters($"{Title}: +{gained} core power", 3f);
    }
}
