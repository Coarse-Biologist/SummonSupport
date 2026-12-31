using SS_Structs;
using UnityEngine;

/// <summary>All the player's knowledge moves to the element they know most of, once; rarer ones add some.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Specialist")]
public class Specialist : Scholar
{
    // With knowledge of a single element there is nothing to move.
    public override bool CanOffer(PlayerStats player)
    {
        int known = 0;
        foreach (ElementKnowledge entry in player.Alchemy.Knowledge)
            if (entry.value > 0) known++;
        return known > 1;
    }

    public override string CardNote(PlayerStats player, FormulaRarity rarity)
    {
        (ElementKnowledge best, int after) = Outcome(player, AmountAt(rarity) / 100f);
        return $"Your {best.elementType} knowledge goes from {best.value} to {after}, all other to 0.";
    }

    public override void OnTaken(OwnedFormula owned)
    {
        AlchemyInventory inventory = owned.Player.Alchemy;
        (ElementKnowledge best, int after) = Outcome(owned.Player, owned.Share);
        foreach (Element element in System.Enum.GetValues(typeof(Element)))
            if (element != Element.None) inventory.SetElementalKnowledge(element, element == best.elementType ? after : 0);
    }

    // The element the player knows most of, and what they would know of it.
    private static (ElementKnowledge best, int after) Outcome(PlayerStats player, float share)
    {
        ElementKnowledge best = default;
        int total = 0;
        foreach (ElementKnowledge entry in player.Alchemy.Knowledge)
        {
            total += entry.value;
            if (entry.value > best.value) best = entry;
        }
        return (best, Mathf.RoundToInt(total * share));
    }
}
