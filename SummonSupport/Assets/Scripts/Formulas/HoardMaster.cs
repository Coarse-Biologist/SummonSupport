using UnityEngine;

/// <summary>For each standing minion beyond two, the player's minions are faster and deal more damage.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Hoard Master")]
public class HoardMaster : Formula_SO
{
    private const int WithoutBonus = 2;

    public override bool CanOffer(PlayerStats player) => player.TotalControlllableMinions > WithoutBonus;

    public override float DamageDealtBonus(OwnedFormula owned, LivingBeing caster, LivingBeing target, Ability ability) => caster is MinionStats ? Bonus(owned) : 0f;

    public override void UpdateStats(OwnedFormula owned) => owned.SetMinionPercent(StatKey.Movement(MovementAttributes.MovementSpeed), Bonus(owned));

    private static float Bonus(OwnedFormula owned) => owned.Share * Mathf.Max(0, owned.StandingMinions().Count - WithoutBonus);
}
