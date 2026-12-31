using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Places a ring of turrets that don't shoot but strike everyone the ability is for within its short Range of them, every
/// FireInterval. The Number mod adds turrets, the Size mod lengthens their reach.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Melee Turret Ability")]
public class MeleeTurretAbility : TurretAbility
{
    [field: Header("Melee turret settings")]
    [field: SerializeField, Min(1)] public int Count { get; private set; } = 3;
    [field: SerializeField, Min(0), Tooltip("Metres from the middle of the ring to each turret.")] public float Spacing { get; private set; } = 1.5f;

    public override float GetReach(ResolvedAbility mods) => Range + mods.SizeBonus;

    protected override bool PlaceTurrets(LivingBeing caster)
    {
        int count = Count + ResolvedAbility.For(this, caster).ExtraCount;
        Vector3 outwards = caster.abilityHandler.GetAim().Direction * (count > 1 ? Spacing : 0f);
        for (int i = 0; i < count; i++)
            if (!PlaceTurret(caster, Quaternion.Euler(0f, 360f * i / count, 0f) * outwards)) return false;
        return true;
    }

    protected override bool Attack(TurretStats turret, Aim aim)
    {
        float reach = GetReach(ResolvedAbility.For(this, turret));
        List<LivingBeing> targets = new();
        Targeting.Find(turret, this, TargetQuery.Sphere(aim.Origin, reach), targets);
        foreach (LivingBeing target in targets)
        {
            CombatStatHandler.HandleEffectPackage(this, turret, target, TargetEffects);
            AbilityVfx.PlayPrefab(OnHitEffect, target.transform.position, Quaternion.identity, target.transform, 3f);
            AbilityVfx.HitBeing(this, target, turret);
        }
        AbilityVfx.Area(this, turret.transform.position, reach);
        return true;
    }

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\n{Count} turrets that strike everyone within {Range} m, for {TurretDuration} seconds";
}
