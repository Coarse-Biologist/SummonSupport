using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A burst of wind throws the caster through the air, the way it is walking or else ahead, over whoever stands there. The
/// burst does the TargetEffects to the enemies around the take-off. The player's own machine moves it
/// (PlayerMovement.Fly); the others see it fly. The Speed mod carries it farther in the same time, the Size mod widens the burst.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Flying Dash Ability")]
public class FlyingDashAbility : Ability
{
    public FlyingDashAbility() => CastAnimation = CastAnimation.None;

    public override bool FiresFromLink => false;

    private const float FartherPerSpeed = 0.1f;

    [field: Header("Flying dash settings (Range is how far it goes)")]
    [field: SerializeField, Min(0)] public float Height { get; private set; } = 2.5f;
    [field: SerializeField, Min(0.1f)] public float FlightSeconds { get; private set; } = 0.9f;
    [field: SerializeField, Min(0), Tooltip("Metres the burst at the take-off reaches.")] public float BurstRadius { get; private set; } = 4f;

    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && Relationships.Between(caster, target) == Relation.Hostile;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        if (!caster.TryGetComponent(out PlayerMovement movement)) return false;
        ResolvedAbility mods = ResolvedAbility.For(this, caster);
        Vector3 place = caster.transform.position;
        float radius = BurstRadius + mods.SizeBonus;

        List<LivingBeing> near = new();
        Targeting.Find(caster, this, TargetQuery.Sphere(place, radius), near);
        foreach (LivingBeing being in near) CombatStatHandler.HandleEffectPackage(this, caster, being, TargetEffects);

        AbilityVfx.Gust(this, place, radius);
        GameObject wake = new($"{Name} wake");
        wake.transform.SetParent(caster.transform, false);
        wake.transform.localPosition = new Vector3(0f, 0.1f, -0.4f); // at the heels, not over the player
        AbilityVfx.AttachProjectile(this, wake.transform, 0.45f);
        Destroy(wake, FlightSeconds);

        if (caster == PlayerStats.Instance) movement.Fly(Range * (1f + mods.SpeedBonus * FartherPerSpeed), Height, FlightSeconds);
        return true;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\n{Range} m through the air\nPushes back enemies within {BurstRadius} m";
}
