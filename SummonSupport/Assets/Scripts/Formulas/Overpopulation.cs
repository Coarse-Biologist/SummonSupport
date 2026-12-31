using UnityEngine;

/// <summary>The storms on the paths of one element have more waves: more danger, and more loot and experience. One asset for each element.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Overpopulation")]
public class Overpopulation : Formula_SO
{
    // Each element has its path in one village, and a path's storm marches once.
    public override bool CanOffer(PlayerStats player)
    {
        WorldGenerator world = WorldGenerator.Instance;
        return world != null && world.Layout != null
            && world.Layout.Villages.Exists(village => village.Index > world.CurrentVillage && village.Paths.Exists(path => path.Element == Elements[0]));
    }

    public override int ExtraWaves(OwnedFormula owned, Element element) => element == Elements[0] ? Mathf.RoundToInt(owned.Amount) : 0;
}
