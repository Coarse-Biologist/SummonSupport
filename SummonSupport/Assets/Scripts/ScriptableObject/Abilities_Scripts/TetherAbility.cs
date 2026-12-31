using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ties a being in front of the caster down for a while (see Tether). An ally is tied to the caster, who takes a share of
/// every hit it takes. An enemy is tied to where it was caught, and gets no farther from there than the leash is long.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Tether Ability")]
public class TetherAbility : Ability
{
    public TetherAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Tether settings")]
    [field: SerializeField, Range(0, 1), Tooltip("The share of an ally's hits the caster takes in its place.")]
    public float DamageShare { get; private set; } = 0.5f;
    [field: SerializeField, Min(0.5f), Tooltip("Metres an enemy can get from where it was caught.")]
    public float LeashLength { get; private set; } = 4f;
    [field: SerializeField, Min(0), Tooltip("Metres beside the aim the target may stand.")]
    public float AimRadius { get; private set; } = 3f;

    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && target.CharacterTag != CharacterTag.Building;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        TargetQuery query = TargetQuery.Line(caster.abilityHandler.GetAim(), Range, AimRadius, 1);
        query.RequireLineOfSight = true;
        query.SeesPastBeings = true;
        query.Shared = true;
        List<LivingBeing> targets = new();
        Targeting.Find(caster, this, query, targets);
        if (targets.Count == 0) return false;

        Tether.Tie(caster, targets[0], this, Duration + ResolvedAbility.For(this, caster).Duration);
        CombatStatHandler.HandleEffectPackage(this, caster, targets[0], TargetEffects);
        AbilityVfx.HitBeing(this, targets[0], caster);
        return true;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo()
        + $"\nLasts {Duration} seconds\nAlly: you take {DamageShare * 100f:0}% of its hits\nEnemy: held within {LeashLength} m of where it was caught";
}
