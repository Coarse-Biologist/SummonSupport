using UnityEngine;

/// <summary>
/// For the short Duration after pressing it, hostile hits don't hurt the caster but come back at their attackers, Reflection
/// times over (CombatStat.DamageReflected). The host judges it, like every hit.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Parry Ability")]
public class ParryAbility : Ability
{
    public ParryAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Parry settings")]
    [field: SerializeField, Min(0), Tooltip("The attacker takes its own damage this many times over.")] public float Reflection { get; private set; } = 2f;
    [field: SerializeField, Tooltip("Follows the caster while it parries, or none.")] public GameObject StanceEffect { get; private set; }

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        if (NetworkSession.IsAuthority) caster.Modifiers.Add(StatKey.Combat(CombatStat.DamageReflected), Reflection, this, Duration);
        AbilityVfx.PlayPrefab(StanceEffect, caster.transform.position, caster.transform.rotation, caster.transform, Duration + .4f);
        AbilityVfx.Area(this, caster.transform.position, 1.5f);
        return true;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\nFor {Duration} seconds, hits go back at the attacker x{Reflection}";
}
