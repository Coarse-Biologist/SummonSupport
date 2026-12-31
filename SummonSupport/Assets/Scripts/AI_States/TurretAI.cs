using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A turret's targeting: it stays where it was placed and, every FireInterval, shoots the being its ability is for
/// within the ability's reach and in sight. Attack turrets shoot the nearest hostile; healing turrets the ally with
/// the lowest share of hitpoints who is hurt. Like creature AI, it runs only on the host (or single player); the
/// shots are casts, which every other machine replays.
/// </summary>
[RequireComponent(typeof(TurretStats), typeof(TurretAbilityHandler))]
public class TurretAI : MonoBehaviour
{
    [SerializeField, Min(0.05f), Tooltip("Seconds before looking again when there was nothing to shoot.")]
    private float searchInterval = 0.25f;

    private TurretStats turret;
    private TurretAbilityHandler abilityHandler;
    private float nextShotTime;
    private readonly List<LivingBeing> found = new();

    private void Awake()
    {
        turret = GetComponent<TurretStats>();
        abilityHandler = GetComponent<TurretAbilityHandler>();
    }

    private void Update()
    {
        if (!NetworkSession.IsAuthority || turret.Dead || turret.Ability == null || PauseGameHandler.TimeStopped) return;
        if (Time.time < nextShotTime) return;

        LivingBeing target = FindTarget(turret.Ability);
        bool shot = target != null && abilityHandler.Fire(turret.Ability, target);
        nextShotTime = Time.time + (shot ? turret.FireInterval : searchInterval);
    }

    private LivingBeing FindTarget(TurretAbility ability)
    {
        bool heals = ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget;
        // Looks from the muzzle, where the shots start, so line of sight matches what the shots can reach.
        Vector3 muzzle = abilityHandler.abilitySpawn != null ? abilityHandler.abilitySpawn.transform.position : transform.position;
        TargetQuery query = TargetQuery.Sphere(muzzle, ability.GetReach(ResolvedAbility.For(ability, turret)));
        // A support turret serves whoever is emptiest in the pool it tops up (hitpoints, power or overshield).
        AttributeType pool = ability.TargetEffects.RestoredPool();
        query.Order = heals ? TargetOrder.LowestPoolShare : TargetOrder.Nearest;
        query.Pool = pool;
        query.RequireLineOfSight = true;
        Targeting.Find(turret, ability, query, found);

        foreach (LivingBeing being in found)
        {
            if (heals ? being.GetPoolShare(pool) < 1f : Relationships.Between(turret, being) == Relation.Hostile && !IsInvisible(being)) return being;
        }
        return null;
    }

    // Invisible beings (light buff) aren't shot at.
    private static bool IsInvisible(LivingBeing being) => being.SE_Handler != null && being.SE_Handler.Invisible;
}
