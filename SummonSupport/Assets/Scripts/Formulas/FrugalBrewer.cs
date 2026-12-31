using UnityEngine;

/// <summary>The first craft at the bench after each storm is cheaper.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Frugal Brewer")]
public class FrugalBrewer : Formula_SO
{
    public override void OnStormEnded(OwnedFormula owned) => owned.Counter = 1;
    public override void OnCrafted(OwnedFormula owned) => owned.Counter = 0;
    public override float CraftDiscount(OwnedFormula owned, CraftKind kind) => owned.Counter > 0 ? owned.Share : 0f;
}
