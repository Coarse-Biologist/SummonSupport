using UnityEngine;

/// <summary>The enemy that last hit the player is marked: their minions go for it, and it takes more damage from them and the player.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Spite")]
public class Spite : Formula_SO
{
    [SerializeField, Min(0), Tooltip("Seconds an enemy stays marked.")] private float duration = 8f;
    [SerializeField, Min(0), Tooltip("How much likelier the minions pick it, as a share: 3 = four times as likely.")] private float preference = 3f;

    public override void OnHitTaken(OwnedFormula owned, LivingBeing attacker)
    {
        if (Relationships.Between(owned.Player, attacker) == Relation.Hostile) owned.Mark(attacker, duration);
    }

    public override float TargetWeightBonus(OwnedFormula owned, LivingBeing target) => owned.IsMarked(target) ? preference : 0f;
    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability) => owned.IsMarked(target) ? owned.Share : 0f;
}
