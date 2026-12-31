using UnityEngine;

/// <summary>
/// For the short Duration after pressing it, hostile hits don't hurt the caster but come back at their attackers, Reflection
/// times over (CombatStat.DamageReflected). The host judges it, like every hit, but by when the player pressed: what a parry can
/// answer lands on another machine's player a little later there (NetworkCombatant.WhenJudged), and one that comes in late is over sooner, one that comes in early later.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Parry Ability")]
public class ParryAbility : Ability
{
    public ParryAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Parry settings")]
    [field: SerializeField, Min(0), Tooltip("The attacker takes its own damage this many times over.")] public float Reflection { get; private set; } = 2f;
    [field: SerializeField, Min(0), Tooltip("Seconds each Duration upgrade adds (each further one a little less).")] public float SecondsPerUpgrade { get; private set; } = 0.1f;
    [field: SerializeField, Tooltip("Follows the caster while it parries, or none.")] public GameObject StanceEffect { get; private set; }

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        float seconds = ResolvedAbility.For(this, caster).DurationOf(Duration, SecondsPerUpgrade);
        float left = seconds - caster.abilityHandler.ReplayLateness;
        if (NetworkSession.IsAuthority && left > 0f) caster.Modifiers.Add(StatKey.Combat(CombatStat.DamageReflected), Reflection, this, left);
        AbilityVfx.PlayPrefab(StanceEffect, caster.transform.position, caster.transform.rotation, caster.transform, seconds + .4f);
        AbilityVfx.Area(this, caster.transform.position, 1.5f);
        return true;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nFor {Duration} seconds, hits go back at the attacker x{Reflection}";
}
