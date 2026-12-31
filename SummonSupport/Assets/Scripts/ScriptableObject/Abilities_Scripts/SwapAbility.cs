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

    private const float BodyRadius = 0.6f; // a player's
    private const float SearchDistance = 6f;
    private const int SearchWays = 12;
    private static readonly Collider[] bodies = new Collider[16];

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
        targetPlace = FreePlace(targetPlace, caster, target);
        casterPlace = FreePlace(casterPlace, caster, target);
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

    // The place itself, or the nearest one around it where no other being stands, who would push an arriving one away.
    private static Vector3 FreePlace(Vector3 place, LivingBeing caster, LivingBeing target)
    {
        if (IsFree(place, caster, target)) return place;
        for (float distance = 0.5f; distance <= SearchDistance; distance += 0.5f)
            for (int way = 0; way < SearchWays; way++)
            {
                Vector3 beside = place + Quaternion.Euler(0f, way * 360f / SearchWays, 0f) * Vector3.forward * distance;
                if (NavMesh.SamplePosition(beside, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) && IsFree(hit.position, caster, target)) return hit.position;
            }
        return place;
    }

    private static bool IsFree(Vector3 place, LivingBeing caster, LivingBeing target)
    {
        int count = Physics.OverlapCapsuleNonAlloc(place + Vector3.up * 0.7f, place + Vector3.up * 1.6f, BodyRadius, bodies, Targeting.LivingBeingMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            LivingBeing being = bodies[i].GetComponentInParent<LivingBeing>();
            if (being != null && being != caster && being != target) return false;
        }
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
