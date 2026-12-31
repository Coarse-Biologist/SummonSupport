using UnityEngine;

/// <summary>Every so many abilities the player uses, one costs no power. Beams neither count nor become free: they cost power as they go.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Surplus Yield")]
public class SurplusYield : Formula_SO
{
    public override float CastDiscount(OwnedFormula owned, LivingBeing caster, Ability ability) =>
        caster is PlayerStats && ability is not BeamAbility && owned.Counter >= Interval(owned) - 1 ? 1f : 0f;

    public override void OnCast(OwnedFormula owned, Ability ability)
    {
        if (ability is not BeamAbility) owned.Counter = (owned.Counter + 1) % Interval(owned);
    }

    private static int Interval(OwnedFormula owned) => Mathf.Max(1, Mathf.RoundToInt(owned.Amount));
}
