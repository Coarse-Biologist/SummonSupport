using UnityEngine;

/// <summary>With few abilities slotted, the player moves faster.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Pack Lightly")]
public class PackLightly : Formula_SO
{
    [SerializeField, Min(0), Tooltip("The most abilities they may have slotted.")] private int mostSlots = 3;

    public override void UpdateStats(OwnedFormula owned)
    {
        // The player moves at the square of the stat (PlayerMovement.HandleMove), so its root makes them this much faster.
        float share = owned.Player.Formulas.FilledSlots <= mostSlots ? Mathf.Sqrt(1f + owned.Share) - 1f : 0f;
        owned.SetPercent(owned.Player, StatKey.Movement(MovementAttributes.MovementSpeed), share);
    }
}
