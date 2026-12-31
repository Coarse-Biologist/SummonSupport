using UnityEngine;

/// <summary>Recycling a minion gives back more of what it cost.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Recycler")]
public class Recycler : Formula_SO
{
    public override float RecycleBonus(OwnedFormula owned) => owned.Share;
}
