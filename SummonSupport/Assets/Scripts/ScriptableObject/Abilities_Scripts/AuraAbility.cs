using UnityEngine;
using System.Collections.Generic;
[CreateAssetMenu(menuName = "Abilities/Aura Ability")]
public class AuraAbility : Ability
{
    public AuraAbility() => CastAnimation = CastAnimation.BuffStart;

    public override AbilityCategory Category => AbilityCategory.Aura;

    [field: SerializeField, Header("Aura settings"), Tooltip("time in [seconds]")]
    public float Radius { get; protected set; } = 2f;

    [field: SerializeField] public GameObject AuraObject { get; protected set; }
    [field: SerializeField] public bool LeaveRotation { get; protected set; } = true;

    [field: SerializeField, Tooltip("How far a split aura searches for a new target.")]
    public float SplitSearchRadius { get; protected set; } = 10f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);

        Transform auraGroup = Aura.CreateAuraGroup(casterStats, this, followCaster: true);
        Transform auraParent = auraGroup != null ? auraGroup : casterStats.transform;

        GameObject auraInstance = Instantiate(AuraObject, casterStats.transform.position, AuraObject.transform.rotation, auraParent);
        Aura auraMonoScript = auraInstance.GetComponent<Aura>();
        if (auraMonoScript != null) auraMonoScript.HandleInstantiation(casterStats, null, this);

        // The Number mod puts one more aura on each of that many beings in front of the caster, which it then follows.
        if (mods.ExtraCount > 0)
        {
            TargetQuery query = TargetQuery.Line(casterStats.abilityHandler.GetAim(), Range + mods.SpeedBonus * .5f, Radius + mods.SizeBonus, mods.ExtraCount);
            query.Shared = true;
            List<LivingBeing> targets = new();
            Targeting.Find(casterStats, this, query, targets);

            foreach (LivingBeing target in targets)
            {
                auraInstance = Instantiate(AuraObject, target.transform.position, AuraObject.transform.rotation, target.transform);
                auraMonoScript = auraInstance.GetComponent<Aura>();
                // The caster's own effects come with the first aura only.
                if (auraMonoScript != null) auraMonoScript.HandleInstantiation(casterStats, target, this, applySelfEffects: false);
            }
        }
        return true;
    }
}
