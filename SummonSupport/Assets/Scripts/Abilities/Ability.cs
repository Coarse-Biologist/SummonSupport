using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;




public abstract class Ability : ScriptableObject
{
    /// <summary>Saves and network messages name the ability by this (see GameCatalog). Given out by GameCatalogSync; -1 until then.</summary>
    [field: SerializeField, HideInInspector] public int Id { get; protected set; } = -1;
    [field: SerializeField] public string Name { get; protected set; }
    [field: SerializeField] public string Description { get; protected set; }

    [field: SerializeField] public Sprite Icon { get; protected set; }
    [field: SerializeField, Range(0, 50)] public float Cooldown { get; protected set; }
    [field: SerializeField] public AttributeType CostType { get; protected set; }
    [field: SerializeField, Min(0)] public float Cost { get; protected set; }
    [field: SerializeField, Min(0)] public float Range { get; protected set; } = 20;
    [field: SerializeField, Min(0)] public float Duration { get; protected set; }
    [field: SerializeField] public AbilityTypeTag AbilityTypeTag { get; protected set; } = AbilityTypeTag.BuffsTarget;
    [field: SerializeField] public List<RelationshipType> ListUsableOn { get; protected set; }
    [field: SerializeField] public EffectPackage TargetEffects { get; protected set; } = new();
    [field: SerializeField] public EffectPackage SelfEffects { get; protected set; } = new();
    [field: SerializeField, Tooltip("Upgrades its kind of ability takes that would do nothing or harm for this one: never offered.")]
    public List<AbilityModTypes> UpgradesNotOffered { get; protected set; } = new();
    [field: SerializeField] public List<Element> ElementTypes { get; protected set; } = new();
    [field: SerializeField] public PhysicalType PhysicalType { get; protected set; } = new();
    [field: SerializeField] public GameObject OnHitEffect { get; protected set; }
    [field: SerializeField] public AbilitySoundPackage Sounds { get; protected set; }
    [field: SerializeField, Tooltip("What the caster plays when it casts this. Each ability type sets its usual one.")]
    public CastAnimation CastAnimation { get; protected set; }

    /// <summary>Seconds its lasting effects (damage or healing over time...) stay on whom it affects: its Duration, or the balance settings' if it has none (most instant hits).</summary>
    public float EffectSeconds => Duration > 0f ? Duration : BalanceSettings_SO.Current.EffectSecondsWithoutDuration;

    /// <summary>The kind of ability it is: players can only craft the kinds their party has learned to (PartyLessons.CanCraft).</summary>
    public virtual AbilityCategory Category => AbilityCategory.None;

    /// <summary>
    /// Whether it comes from the minion or guard its caster has linked minds with (AbilityHandler.LinkTo) instead of the
    /// caster. Not for abilities that move the caster or only concern it.
    /// </summary>
    public virtual bool FiresFromLink => true;

    public virtual string DisplayAbilityInfo()
    {
        string abilityInfo = $"{Name}";

        abilityInfo += $"\n{Description}";
        abilityInfo += $"\nCost : {Cost} {GeneralFunctions.GetCleanEnumString(CostType)}";
        abilityInfo += $"\nCooldown : {Cooldown} seconds";

        string elementTypes = "\n";
        if (ElementTypes.Count() > 0 && !ElementTypes.Contains(Element.None))
        {
            foreach (Element element in ElementTypes)
            {
                elementTypes += $"{element}, ";
            }
            abilityInfo += $"\nElement Types : {elementTypes}";
        }

        if (PhysicalType != PhysicalType.None)
        {
            abilityInfo += $"\nPhysical Type : {PhysicalType}";
        }
        string targetEffects = TargetEffects.GetPackageInfo();
        if (targetEffects != "")
        {
            abilityInfo += $"\n Target Effects : {TargetEffects.GetPackageInfo()}";
        }
        string selfEffects = SelfEffects.GetPackageInfo();
        if (selfEffects != "")
        {
            abilityInfo += $"\n Self Effects : {SelfEffects.GetPackageInfo()}";
        }
        return abilityInfo;
    }

    /// <summary>
    /// Uses the ability. Returns true if it did something, which is what makes the cast cost power and start its
    /// cooldown (see AbilityHandler.CastAbility); return false when nothing happened.
    /// </summary>
    public abstract bool Activate(CastContext cast);


    /// <summary>
    /// Who this ability may affect, from ListUsableOn: Friendly means the caster and its allies, Hostile its enemies.
    /// (Derived, so existing ability assets keep working unchanged.)
    /// </summary>
    public TargetFilter TargetFilter
    {
        get
        {
            TargetFilter filter = TargetFilter.None;
            if (ListUsableOn == null) return filter;
            if (ListUsableOn.Contains(RelationshipType.Friendly)) filter |= TargetFilter.Self | TargetFilter.Allies;
            if (ListUsableOn.Contains(RelationshipType.Hostile)) filter |= TargetFilter.Enemies;
            return filter;
        }
    }

    /// <summary>
    /// The one rule for whether this ability may affect a being: it must be alive, and either be someone the ability is
    /// for (see TargetFilter and Relationships: charm and madness included), or be another being with elemental synergy
    /// with the ability (a caster's own ability never affects it through synergy).
    /// </summary>
    public virtual bool CanAffect(LivingBeing caster, LivingBeing target)
    {
        if (caster == null || target == null || target.Dead) return false;

        TargetFilter filter = TargetFilter;
        Relation relation = Relationships.Between(caster, target);
        if (relation == Relation.Self) return (filter & TargetFilter.Self) != 0;
        if (HasElementalSynergy(this, target)) return true;
        return relation == Relation.Ally ? (filter & TargetFilter.Allies) != 0 : (filter & TargetFilter.Enemies) != 0;
    }

    /// <summary>Whether its damage grows and shrinks with the caster's affinity for its element.</summary>
    public virtual bool ScalesWithAffinity => true;

    /// <summary>What its hit does to this target, before the caster's strength and the target's resistances.</summary>
    /// <param name="listed">The damage in the effect package.</param>
    /// <param name="bought">What the Damage mod adds.</param>
    public virtual float DamageTo(LivingBeing target, float listed, float bought) => listed + bought;

    /// <summary>Whether the target's affinity for one of the ability's elements is so high that the ability helps it.</summary>
    public static bool HasElementalSynergy(Ability ability, LivingBeing potentialTarget)
    {
        foreach (Element element in ability.ElementTypes)
            if (potentialTarget.ThrivesOn(element)) return true;
        return false;
    }

    public static int GetCoreCraftingCost(Ability ability)
    {
        if (ability == null) throw new System.Exception("You are trying to access the core cost of an ability which is null.");
        if (GameCatalog.Current.IsSpecial(ability)) return BalanceSettings_SO.Current.SpecialAbilityCost;
        int modifier = ability is BeamAbility ? BalanceSettings_SO.Current.BeamLearnCostMultiplier : 1;
        return ((int)ability.Cooldown + 1) * ((int)ability.Cost + 1) * (modifier);
    }

    public void KnockInTheAir(LivingBeing caster, Rigidbody target)
    {
        if (target != null)
        {
            Vector3 pos = caster.transform.position;
            target.AddForce((target.transform.position - new Vector3(pos.x, pos.y - 10, pos.z)).normalized * 30, ForceMode.Impulse);
        }
    }


}


