using System.Collections.Generic;
using UnityEngine;
using System.Collections;


[CreateAssetMenu(menuName = "Abilities/Teleport Ability")]
public class TeleportAbility : Ability
{
    public TeleportAbility() => CastAnimation = CastAnimation.BuffHold;

    [Header("Teleport settings")]

    [field: SerializeField] public Ability ActivateOnUse { get; private set; }
    [field: SerializeField] public Ability ActivateOnArrive { get; private set; }
    [field: SerializeField] public GameObject EffectOnActivate { get; private set; }
    [field: SerializeField] public float ActivationSpeed { get; private set; } = .3f;

    private const float BaseCastRadius = 4f;
    private const float SpeedDelayReductionPerMod = .05f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);
        TargetQuery query = TargetQuery.Line(casterStats.abilityHandler.GetAim(), Range, BaseCastRadius + mods.SizeBonus * .5f, 1 + mods.ExtraCount);
        query.Shared = true;
        List<LivingBeing> validTargets = new();
        Targeting.Find(casterStats, this, query, validTargets);
        if (validTargets.Count == 0) return false;

        if (ActivateOnUse != null) ActivateOnUse.Activate(new CastContext(casterStats));
        CoroutineManager.Instance.StartCustomCoroutine(TeleportToTargets(casterStats, validTargets));
        return true;
    }


    private IEnumerator TeleportToTargets(LivingBeing casterStats, List<LivingBeing> targets)
    {
        float activationDelay = GetActivationDelay(casterStats);

        foreach (LivingBeing target in targets)
        {
            if (casterStats == null || target == null) continue;

            if (EffectOnActivate != null)
                Instantiate(EffectOnActivate, casterStats.transform.position, Quaternion.identity, casterStats.transform);

            yield return new WaitForSeconds(activationDelay);

            casterStats.transform.position = Vector3.Lerp(casterStats.transform.position, target.transform.position, .8f);
            ApplyArrivalEffects(casterStats, target);
        }
    }

    private float GetActivationDelay(LivingBeing casterStats)
    {
        float delay = ActivationSpeed;
        delay -= ResolvedAbility.For(this, casterStats).Speed * SpeedDelayReductionPerMod;
        return Mathf.Max(.05f, delay);
    }

    private void ApplyArrivalEffects(LivingBeing casterStats, LivingBeing target)
    {
        // Child abilities own their own effect packages, so do not apply this ability's effects twice.
        if (ActivateOnArrive != null)
        {
            ActivateOnArrive.Activate(new CastContext(casterStats));
            return;
        }

        CombatStatHandler.HandleEffectPackage(this, casterStats, target, TargetEffects);
        CombatStatHandler.HandleEffectPackage(this, casterStats, casterStats, SelfEffects);
    }
}
