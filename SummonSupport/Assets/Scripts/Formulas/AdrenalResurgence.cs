using UnityEngine;

/// <summary>A minion that is revived attacks faster for a while.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Adrenal Resurgence")]
public class AdrenalResurgence : Formula_SO
{
    [SerializeField, Min(0), Tooltip("Seconds it lasts.")] private float duration = 10f;

    public override void OnMinionRevived(OwnedFormula owned, MinionStats minion) =>
        minion.Modifiers.AddPercent(StatKey.Movement(MovementAttributes.AttackSpeed), owned.Share, owned, duration);
}
