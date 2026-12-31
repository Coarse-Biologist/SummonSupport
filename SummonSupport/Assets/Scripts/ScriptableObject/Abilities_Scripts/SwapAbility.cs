using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The caster and a being in front of it, friend or foe, change places. The target gets the TargetEffects and the caster the
/// SelfEffects. Every machine replays it: a player is moved by its own machine, a creature by the host.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Swap Ability")]
public class SwapAbility : Ability
{
    public SwapAbility() => CastAnimation = CastAnimation.BuffStart;

    public override bool FiresFromLink => false;

    [field: Header("Swap settings")]
    [field: SerializeField, Tooltip("Plays where each of the two arrives.")] public GameObject ArrivalEffect { get; private set; }
    [field: SerializeField, Min(0), Tooltip("Metres beside the aim the target may stand.")]
    public float AimRadius { get; private set; } = 3f;

    // Only what can be somewhere else: no turrets or buildings.
    public override bool CanAffect(LivingBeing caster, LivingBeing target) =>
        base.CanAffect(caster, target) && (target is PlayerStats || target.TryGetComponent(out AIStateHandler _));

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

        LivingBeing target = targets[0];
        Vector3 casterPlace = caster.transform.position, targetPlace = target.transform.position;
        Move(caster, targetPlace);
        Move(target, casterPlace);
        ShowArrival(targetPlace);
        ShowArrival(casterPlace);
        CombatStatHandler.HandleEffectPackage(this, caster, target, TargetEffects);
        CombatStatHandler.HandleEffectPackage(this, caster, caster, SelfEffects);
        AbilityVfx.Heal(this, target.transform);
        AbilityVfx.Heal(this, caster.transform);
        return true;
    }

    private static void Move(LivingBeing being, Vector3 place)
    {
        if (being.TryGetComponent(out PlayerMovement movement))
        {
            if (being == PlayerStats.Instance) movement.Teleport(place, being.transform.rotation);
        }
        // A creature stands on the NavMesh, which may end a little beside where a player can stand.
        else if (NetworkSession.IsAuthority && being.TryGetComponent(out AIStateHandler brain) && NavMesh.SamplePosition(place, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            brain.Teleport(hit.position);
    }

    private void ShowArrival(Vector3 place)
    {
        AbilityVfx.PlayPrefab(ArrivalEffect, place, Quaternion.identity, null, 2f);
        AbilityVfx.Area(this, place, 1.5f);
    }
}
