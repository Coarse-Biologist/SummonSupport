using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Target Mouse Ability")]
public class TargetMouseAbility : Ability
{
    public TargetMouseAbility() => CastAnimation = CastAnimation.BuffStart;

    [field: Header("settings")]
    [field: SerializeField] public GameObject SpawnEffectOnHit { get; set; }
    [field: SerializeField] public EffectOrientation EffectOrientation { get; set; } = EffectOrientation.Identity;


    private List<LivingBeing> GetTargets(LivingBeing caster)
    {
        ResolvedAbility mods = ResolvedAbility.For(this, caster);
        TargetQuery query = TargetQuery.Line(caster.abilityHandler.GetAim(), Range + mods.SpeedBonus * .5f, 4f + mods.SizeBonus * .5f, 1 + mods.ExtraCount);
        // Point and click can't reach a being that is completely blocked by another collider.
        query.RequireLineOfSight = true;
        query.Shared = true;
        List<LivingBeing> targets = new();
        Targeting.Find(caster, this, query, targets);
        return targets;
    }

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        //Debug.Log($"Activating the targetMouse ability {this.Name}");

        bool usedAbility = false;
        foreach (LivingBeing target in GetTargets(casterStats))
        {
            if (target != null)
            {
                // Used if it worked on any target, so a later invalid target doesn't make the cast free.
                if (ActivateAbility(casterStats, target))
                {
                    usedAbility = true;
                    SpawnEffect(target, casterStats);
                    if (casterStats == target)
                    {
                        CombatStatHandler.HandleEffectPackage(this, casterStats, target, SelfEffects);
                    }
                    else
                    {
                        CombatStatHandler.HandleEffectPackage(this, casterStats, target, TargetEffects);
                    }
                }
            }
        }
        return usedAbility;
    }


    public bool ActivateAbility(LivingBeing casterStats, LivingBeing targetLivingBeing)
    {
        if (casterStats != null && targetLivingBeing != null)
        {
            if (!CanAffect(casterStats, targetLivingBeing))
            {
                //Debug.Log($"returning false");
                return false;
            }
            else
            {
                //Debug.Log($"returning true");
                return true;
            }
        }
        else
        {
            //Debug.Log($"returning false");
            return false;
        }
    }





    private void SpawnEffect(LivingBeing targetLivingBeing, LivingBeing Caster)
    {
        GameObject instance;
        Quaternion rotation = Quaternion.identity;
        Transform effectChild; // if there is a special force field which must be handled separately
        if (EffectOrientation == EffectOrientation.TowardCaster)
        {
            var direction = (targetLivingBeing.transform.position - Caster.transform.position).normalized;
            rotation = Quaternion.LookRotation(direction);
        }
        if (SpawnEffectOnHit != null)
        {
            instance = Instantiate(SpawnEffectOnHit, targetLivingBeing.transform.position, rotation, targetLivingBeing.transform.transform);
            if (instance.transform.GetComponentInChildren<ParticleSystemForceField>() != null)
            {

                effectChild = instance.transform.GetComponentInChildren<ParticleSystemForceField>().transform;
                effectChild.transform.position = Caster.transform.position;
                effectChild.transform.SetParent(Caster.transform);

                Destroy(effectChild.gameObject, 3f);
            }
            Destroy(instance, 3f);

        }
        AbilityVfx.HitBeing(this, targetLivingBeing, Caster);
    }
}

