using UnityEngine;

/// <summary>A minion that hits an enemy suffering one of the status effects moves and attacks faster for a while.</summary>
[CreateAssetMenu(menuName = "SummonSupport/Formulas/Steam Engine")]
public class SteamEngine : Formula_SO
{
    [SerializeField, Tooltip("Any one of them is enough.")] private StatusEffects[] effects;
    [SerializeField, Min(0)] private float seconds = 3f;

    public override bool CanOffer(PlayerStats player) => System.Array.Exists(effects, effect => StatusEffectFormula.IsInflictedBy(player, effect));

    public override void OnHitDealt(OwnedFormula owned, LivingBeing dealer, LivingBeing target)
    {
        if (dealer is not MinionStats || target.SE_Handler == null) return;
        if (!System.Array.Exists(effects, effect => target.SE_Handler.InEffect(effect.EffectType))) return;
        dealer.Modifiers.SetPercent(StatKey.Movement(MovementAttributes.MovementSpeed), owned.Share, owned, seconds);
        dealer.Modifiers.SetPercent(StatKey.Movement(MovementAttributes.AttackSpeed), owned.Share, owned, seconds);
    }
}
