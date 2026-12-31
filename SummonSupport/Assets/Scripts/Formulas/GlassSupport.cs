using UnityEngine;

/// <summary>The player's minions deal more damage, and the player has less health.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Glass Support")]
public class GlassSupport : Formula_SO
{
    [SerializeField, Range(0, 0.9f), Tooltip("How much less health the player has (0.4 = 40% less).")] private float healthLost = 0.4f;

    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability) => caster is MinionStats ? owned.Share : 0f;
    public override void UpdateStats(OwnedFormula owned) => owned.SetPercent(owned.Player, StatKey.Attribute(AttributeType.MaxHitpoints), -healthLost);
}
