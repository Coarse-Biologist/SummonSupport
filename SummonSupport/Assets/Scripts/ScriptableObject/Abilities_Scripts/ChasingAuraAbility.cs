using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lets auras loose at beings within Range: each goes after one of them (several share if there are fewer), and after
/// the next one near when that one dies, until the auras run out (see Aura.Chase). The Number mod adds auras; those that
/// split off one that caught someone (the MaxSplit mod) hunt too.
/// </summary>
[CreateAssetMenu(menuName = "Abilities/Chasing Aura Ability")]
public class ChasingAuraAbility : AuraAbility
{
    [field: Header("Chasing aura settings")]
    [field: SerializeField, Min(1)] public int Count { get; private set; } = 3;
    [field: SerializeField, Min(0), Tooltip("Metres per second.")] public float ChaseSpeed { get; private set; } = 5f;

    public override bool Activate(CastContext cast)
    {
        LivingBeing caster = cast.Caster;
        ResolvedAbility mods = ResolvedAbility.For(this, caster);
        int count = Count + mods.ExtraCount;
        LivingBeing source = caster.abilityHandler.CastSource;

        TargetQuery query = TargetQuery.Sphere(source.transform.position, Range, count);
        query.Shared = true;
        List<LivingBeing> targets = new();
        Targeting.Find(caster, this, query, targets);
        // With no one to chase, nothing happened, so the cast costs nothing.
        if (targets.Count == 0) return false;

        Transform group = Aura.CreateAuraGroup(source, this, followCaster: false);
        for (int i = 0; i < count; i++)
        {
            Vector3 around = Quaternion.Euler(0f, 360f * i / count, 0f) * source.transform.forward;
            GameObject auraObject = Instantiate(AuraObject, source.transform.position + around, AuraObject.transform.rotation, group);
            if (!auraObject.TryGetComponent(out Aura aura)) continue;
            LivingBeing target = targets[i % targets.Count];
            aura.HandleInstantiation(caster, target, this, applySelfEffects: i == 0);
            SendAfter(aura, target, mods);
        }
        return true;
    }

    /// <summary>Has one of its auras hunt, the target first (or, with none, whoever comes near).</summary>
    public void SendAfter(Aura aura, LivingBeing target, ResolvedAbility mods) => aura.Chase(target, ChaseSpeed + mods.SpeedBonus * .5f, SplitSearchRadius);

    public override string DisplayAbilityInfo() => base.DisplayAbilityInfo() + $"\n{Count} auras chase enemies for {Duration} seconds";
}
