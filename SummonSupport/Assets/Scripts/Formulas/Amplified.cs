using UnityEngine;

/// <summary>The village's guards deal more elemental damage, by a share of the player's highest affinity.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Amplified")]
public class Amplified : Formula_SO
{
    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability)
    {
        if (caster is not GuardStats || !ability.ElementTypes.Exists(element => element != Element.None)) return 0f;
        owned.Player.GetHighestAffinity(out float affinity);
        return owned.Share * affinity / 100f;
    }
}
