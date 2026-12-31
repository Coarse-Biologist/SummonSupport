using UnityEngine;

/// <summary>While every ability slot of the player is filled, their minions are faster.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Carry Their Burden")]
public class CarryTheirBurden : Formula_SO
{
    public override void UpdateStats(OwnedFormula owned)
    {
        bool full = owned.Player.Formulas.FilledSlots >= PlayerAbilityHandler.SlotCount;
        owned.SetMinionPercent(StatKey.Movement(MovementAttributes.MovementSpeed), full ? owned.Share : 0f);
    }
}
