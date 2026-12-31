using UnityEngine;

/// <summary>All the player's affinities and knowledge become the same, once, and no affinity ever counts for much more.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Generalist")]
public class Generalist : Scholar
{
    [SerializeField, Min(0), Tooltip("How far affinities can still grow.")] private float room = 10f;

    private static readonly Element[] elements = System.Array.FindAll((Element[])System.Enum.GetValues(typeof(Element)), element => element != Element.None);

    public override string CardNote(PlayerStats player, FormulaRarity rarity)
    {
        Element best = player.GetHighestAffinity(out float affinity);
        return affinity > AmountAt(rarity) + room ? $"Your {best} affinity would fall from {affinity:0} to {AmountAt(rarity):0}." : null;
    }

    public override void OnTaken(OwnedFormula owned)
    {
        foreach (Element element in elements)
        {
            owned.Player.SetAffinity(element, owned.Amount);
            owned.Player.Alchemy.SetElementalKnowledge(element, Mathf.RoundToInt(owned.Amount));
        }
    }

    public override float LimitAffinity(OwnedFormula owned, Element element, float affinity) => Mathf.Min(affinity, owned.Amount + room);
}
