using System.Collections.Generic;
using UnityEngine;
using System.Collections;


[CreateAssetMenu(menuName = "Abilities/Teleport Ability")]
public class TeleportAbility : Ability
{
    public TeleportAbility() => CastAnimation = CastAnimation.BuffHold;

    public override AbilityCategory Category => AbilityCategory.Teleport;
    public override bool FiresFromLink => false;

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
        CoroutineManager.Instance.StartCustomCoroutine(TeleportToTargets(casterStats, validTargets, cast));
        return true;
    }


    private IEnumerator TeleportToTargets(LivingBeing casterStats, List<LivingBeing> targets, CastContext cast)
    {
        float activationDelay = GetActivationDelay(casterStats);
        LivingBeing reached = null;

        foreach (LivingBeing target in targets)
        {
            if (casterStats == null || target == null) continue;

            if (EffectOnActivate != null)
                Instantiate(EffectOnActivate, casterStats.transform.position, Quaternion.identity, casterStats.transform);

            yield return new WaitForSeconds(activationDelay);
            if (casterStats == null) yield break;
            if (target == null) continue; // gone during the delay

            casterStats.transform.position = Vector3.Lerp(casterStats.transform.position, target.transform.position, .8f);
            reached = target;
            ApplyArrivalEffects(casterStats, target);
        }

        // Also when every target was gone: what waits for the arrival was paid for with the cast.
        if (casterStats != null)
            cast.Arrived?.Invoke(reached != null ? reached.transform.position : casterStats.transform.position + cast.Rotation * Vector3.forward * 10f);
    }

    private float GetActivationDelay(LivingBeing casterStats)
    {
        float delay = ActivationSpeed;
        delay -= ResolvedAbility.For(this, casterStats).Speed * SpeedDelayReductionPerMod;
        return Mathf.Max(.05f, delay);
    }

    private void ApplyArrivalEffects(LivingBeing casterStats, LivingBeing target)
    {
        // The mods of a teleport with an arrival ability belong to that ability (AbilityModHandler.GetModTarget), which
        // applies them; applying them to the teleport's own effects too would count them twice.
        bool ownsMods = ActivateOnArrive == null;
        CombatStatHandler.HandleEffectPackage(this, casterStats, target, TargetEffects, applyMods: ownsMods);
        CombatStatHandler.HandleEffectPackage(this, casterStats, casterStats, SelfEffects, applyMods: ownsMods);

        if (ActivateOnArrive != null) ActivateOnArrive.Activate(new CastContext(casterStats));
    }
}
