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

    /// <summary>Puts the aura on a being, which it follows, as the caster's.</summary>
    public void PutOn(LivingBeing being, LivingBeing caster)
    {
        Transform auraGroup = Aura.CreateAuraGroup(being, this, followCaster: true);
        Transform auraParent = auraGroup != null ? auraGroup : being.transform;
        GameObject auraInstance = Instantiate(AuraObject, being.transform.position, AuraObject.transform.rotation, auraParent);
        if (auraInstance.TryGetComponent(out Aura aura)) aura.HandleInstantiation(caster, null, this);
    }

    public override bool Activate(CastContext cast)
    {
        LivingBeing casterStats = cast.Caster;
        ResolvedAbility mods = ResolvedAbility.For(this, casterStats);

        PutOn(casterStats.abilityHandler.CastSource, casterStats);

        // The Number mod puts one more aura on each of that many beings in front of the caster, which it then follows.
        if (mods.ExtraCount > 0)
        {
            TargetQuery query = TargetQuery.Line(casterStats.abilityHandler.GetAim(), Range + mods.SpeedBonus * .5f, Radius + mods.SizeBonus, mods.ExtraCount);
            query.Shared = true;
            List<LivingBeing> targets = new();
            Targeting.Find(casterStats, this, query, targets);

            foreach (LivingBeing target in targets)
            {
                GameObject auraInstance = Instantiate(AuraObject, target.transform.position, AuraObject.transform.rotation, target.transform);
                Aura auraMonoScript = auraInstance.GetComponent<Aura>();
                // The caster's own effects come with the first aura only.
                if (auraMonoScript != null) auraMonoScript.HandleInstantiation(casterStats, target, this, applySelfEffects: false);
            }
        }
        return true;
    }
}
