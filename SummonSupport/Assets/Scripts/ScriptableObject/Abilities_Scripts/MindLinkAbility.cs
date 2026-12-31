using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// For Duration seconds, the player's abilities start from one of their minions or guards and aim themselves at the nearest
/// target they are meant for (AbilityHandler.LinkTo). The link goes to the one the player has selected; with several
/// or none selected, to the nearest of them.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Mind Link Ability")]
public class MindLinkAbility : Ability
{
    public MindLinkAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Mind link settings")]
    [field: SerializeField, Tooltip("Follows the linked one while the link lasts.")] public GameObject LinkEffect { get; private set; }

    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && target is MinionStats or GuardStats;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        // Only the caster's own machine knows whom they selected; the others are told.
        List<LivingBeing> targets = new();
        if (caster == PlayerStats.Instance && Nearest(caster) is LivingBeing chosen) targets.Add(chosen);
        Targeting.Share(caster, this, targets);
        if (targets.Count == 0) return false;

        LivingBeing ally = targets[0];
        float seconds = ResolvedAbility.For(this, caster).DurationOf(Duration);
        caster.abilityHandler.LinkTo(ally, seconds);
        AbilityVfx.PlayPrefab(LinkEffect, AbilityVfx.CentreOf(ally), Quaternion.identity, ally.transform, seconds);
        AbilityVfx.HitBeing(this, ally, caster);
        return true;
    }

    private LivingBeing Nearest(LivingBeing caster)
    {
        LivingBeing nearest = null;
        float nearestDistance = Range * Range;
        foreach (LivingBeing being in CommandMinion.Recipients())
        {
            float distance = (being.transform.position - caster.transform.position).sqrMagnitude;
            if (distance > nearestDistance || !CanAffect(caster, being)) continue;
            nearest = being;
            nearestDistance = distance;
        }
        return nearest;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nLasts {Duration} seconds";
}
