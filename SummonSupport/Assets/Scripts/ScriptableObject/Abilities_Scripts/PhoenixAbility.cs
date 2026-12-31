using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sets the player's minions within Range alight for Duration seconds (see PhoenixFlame). One that falls meanwhile bursts,
/// which does the TargetEffects to the enemies around it, and rises again; one that doesn't is strengthened afterwards.
/// The Size mod widens the burst.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Phoenix Ability")]
public class PhoenixAbility : EmpowerMinionsAbility
{
    [field: Header("Phoenix settings")]
    [field: SerializeField, Min(0), Tooltip("Metres the burst of a falling minion reaches.")] public float BurstRadius { get; private set; } = 5f;
    [field: SerializeField, Min(0), Tooltip("Seconds it lies in the flames before it rises.")] public float RiseDelay { get; private set; } = 1f;
    [field: SerializeField, Range(0.01f, 1f), Tooltip("Share of its health it rises with (0.5 = half).")] public float RiseHealth { get; private set; } = 0.5f;
    [field: SerializeField, Min(0), Tooltip("Seconds the empower settings last for a minion that didn't fall.")] public float BoostDuration { get; private set; } = 10f;

    protected override void Empower(LivingBeing caster, MinionStats minion, float seconds) => PhoenixFlame.Light(this, caster, minion, seconds);

    /// <summary>Every machine: the minion falls and bursts. The burst is the caster's, so the caster's affinity decides how strong it is.</summary>
    public void Burst(LivingBeing caster, MinionStats minion)
    {
        Vector3 place = minion.transform.position;
        float radius = BurstRadius + ResolvedAbility.For(this, caster).SizeBonus;
        AbilityVfx.Area(this, place, radius);
        AbilityVfx.Impact(this, place + Vector3.up, caster, 3f);
        if (caster == null) return; // left the game

        List<LivingBeing> hit = new();
        Targeting.Find(caster, this, TargetQuery.Sphere(place, radius), hit);
        foreach (LivingBeing being in hit) CombatStatHandler.HandleEffectPackage(this, caster, being, TargetEffects);
    }

    protected override string EmpowerInfo() =>
        $"\nOne that falls bursts ({BurstRadius} m) and rises again with {RiseHealth * 100f:0}% health\nOne that doesn't fall gets, for {BoostDuration} seconds afterwards:" + base.EmpowerInfo();
}
