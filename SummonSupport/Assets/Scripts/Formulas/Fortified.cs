using UnityEngine;

/// <summary>The village's guards resist the player's strongest element, by a share of the player's affinity to it.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Fortified")]
public class Fortified : Formula_SO
{
    [SerializeField, Range(0, 100), Tooltip("The most it gives. At 100 the element does nothing to a guard, and above it heals them.")] private float most = 90f;

    public override void UpdateStats(OwnedFormula owned)
    {
        Element strongest = owned.Player.GetHighestAffinity(out float affinity);
        foreach (GuardStats guard in GuardStats.All)
            foreach (Element element in System.Enum.GetValues(typeof(Element)))
                guard.Modifiers.SetAmount(StatKey.Affinity(element), element == strongest && element != Element.None ? Mathf.Min(most, affinity * owned.Share) : 0f, owned);
    }
}
