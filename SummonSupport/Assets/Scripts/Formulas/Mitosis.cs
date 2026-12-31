using UnityEngine;

/// <summary>Every so many levels of the player, one of their minions duplicates itself, if there is room for another.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Mitosis")]
public class Mitosis : Formula_SO
{
    public override void OnLevelUp(OwnedFormula owned, int level)
    {
        if (level % Mathf.Max(1, Mathf.RoundToInt(owned.Amount)) != 0 || !AlchemyHandler.Instance.HasRoomForMinion) return;
        var minions = owned.StandingMinions();
        if (minions.Count > 0) AlchemyHandler.Instance.DuplicateMinion(minions[Random.Range(0, minions.Count)]);
    }
}
