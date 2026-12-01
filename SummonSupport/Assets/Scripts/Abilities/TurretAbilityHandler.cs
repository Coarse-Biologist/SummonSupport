using UnityEngine;

/// <summary>
/// A turret's ability handler: its shots are casts of its TurretAbility, so they are shared and replayed on every
/// machine like any other cast (see AbilityHandler.CastAbility).
/// </summary>
public class TurretAbilityHandler : AbilityHandler
{
    /// <summary>Shoots the turret's ability at the target. Returns whether it shot.</summary>
    public bool Fire(TurretAbility ability, LivingBeing target)
    {
        if (ability == null || target == null) return false;

        // From the turret's centre, which the head turns around (the muzzle moves as the head turns).
        Vector3 direction = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
        return CastAbility(ability, target.transform.position, Quaternion.LookRotation(direction, Vector3.up));
    }

    /// <summary>A turret's shots cost nothing: its caster paid for them when placing it.</summary>
    public override float GetModifiedCost(Ability ability) => 0f;

    public override bool UsesPower => false;
}
