using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;
using SummonSupportEvents;
using System;

/// <summary>
/// Applies an ability's effect package to a target: heals, damage, damage and heal over time, status effects
/// and temporary attribute changes.
///
/// Every application gets its own <see cref="EffectContext"/>, so nothing is shared between hits. Anything that lasts
/// (damage over time, buffs, debuffs) is a modifier on the target (LivingBeing.Modifiers), which ends by itself.
/// </summary>
public static class CombatStatHandler
{
    // doesnt use or recognize percentage based damage
    private const float AffinityDamageScalar = 100f; // relevant caster affinity will be divided by this to modify damage. max affinity doubles elemental damage
    private const float MinDamageScalar = .4f; //minimum modifier. once 40 affinity is surpassed, affinity scaling will increase.

    /// <summary>One application of an effect package, with the values after mods.</summary>
    private sealed class EffectContext
    {
        public Ability Ability;
        public LivingBeing Caster;
        public LivingBeing Target;
        /// <summary>Keeps lasting effects from running out while it holds the target (e.g. the aura that applied them).</summary>
        public IEffectHolder Holder;
        public List<StatusEffects> StatusEffects;
        public float Damage;
        public float DamageOverTime;
        public float Heal;
        public float HealOverTime;
        public float Duration;
    }

    private static void RecordAttacker(LivingBeing caster, LivingBeing target)
    {
        if (caster == null || !target.TryGetComponent(out NetworkEnemy enemy)) return;
        if (caster.TryGetComponent(out NetworkPlayer player) && player.IsSpawned) enemy.RecordAttacker(player.OwnerClientId);
        // A minion's hits count as its crafter's, so the crafter gets the final-hit XP bonus.
        else if (caster is MinionStats && caster.TryGetComponent(out NetworkEnemy minion) && minion.IsSpawned) enemy.RecordAttacker(minion.CrafterClientId);
    }

    /// <param name="holder">Optional: while it holds the target, the package's lasting effects don't count down.</param>
    public static void HandleEffectPackage(Ability ability, LivingBeing caster, LivingBeing target, EffectPackage effectPackage, IEffectHolder holder = null)
    {
        // Every machine replays every cast (see NetworkCombatant), but only the host's copy changes networked beings.
        // Clients' copies of the ability are visual only.
        if (NetworkSession.IsOnline && target.TryGetComponent(out NetworkObject targetObject) && targetObject.IsSpawned)
        {
            if (!NetworkManager.Singleton.IsServer) return;
            RecordAttacker(caster, target);
        }

        EffectContext context = CreateContext(ability, caster, target, effectPackage, holder);

        PlayImpactSound(ability, target);

        ApplyHeal(context);

        ApplyDamageOverTime(context);

        ApplyOverTime(context, context.HealOverTime);

        ApplyDamage(context, effectPackage.Damage, effectPackage.SpecialAbilityAttribute);

        ApplyStatusEffects(context);

        foreach (TempAttrIncrease_AT tempChange in effectPackage.AttributeUp)
            ApplyTempChange(context, tempChange);

        foreach (TempAttrDecrease_AT tempChange in effectPackage.AttributeDown)
            ApplyTempChange(context, tempChange);
    }

    private static EffectContext CreateContext(Ability ability, LivingBeing caster, LivingBeing target, EffectPackage effectPackage, IEffectHolder holder)
    {
        EffectContext context = new()
        {
            Ability = ability,
            Caster = caster,
            Target = target,
            Holder = holder,
            StatusEffects = new List<StatusEffects>(effectPackage.StatusEffects),
            Damage = effectPackage.Damage.Value,
            DamageOverTime = effectPackage.DamageOverTime.Value,
            Heal = effectPackage.Heal.Value,
            HealOverTime = effectPackage.HealOverTime.Value,
            Duration = ability.Duration
        };

        // Mods are the players' (see AbilityModHandler), so enemies' abilities don't get them.
        AbilityModHandler modHandler = caster is not EnemyStats ? AbilityModHandler.Instance : null;
        if (modHandler != null)
        {
            foreach (StatusEffects se in modHandler.GetModStatusEffects(ability))
                context.StatusEffects.Add(se);

            context.Damage += modHandler.GetModAttributeByType(ability, AbilityModTypes.Damage); // damage increase from mods
            context.DamageOverTime += modHandler.GetModAttributeByType(ability, AbilityModTypes.DamageOverTime); // DOT increase from mods
            context.Heal += modHandler.GetModAttributeByType(ability, AbilityModTypes.Heal); // heal increase from mods
            context.HealOverTime += modHandler.GetModAttributeByType(ability, AbilityModTypes.HealOverTime); // HOT increase from mods
            context.Duration += modHandler.GetModAttributeByType(ability, AbilityModTypes.Duration);
        }
        return context;
    }

    private static void ApplyStatusEffects(EffectContext context)
    {
        if (context.StatusEffects.Count == 0 || context.Target.SE_Handler == null) return;
        foreach (StatusEffects status in context.StatusEffects)
            context.Target.SE_Handler.AlterStatusEffectList(status, true);
    }

    #region Damage, heal, temporary attributes and damage over time
    private static float ApplyDamage(EffectContext context, Damage_AT damage_AT, SpecialAbilityAttribute specialAbilityAttribute = SpecialAbilityAttribute.None)
    {
        if (context.Damage <= 0) return 0;

        EventDeclarer.ShakeCamera?.Invoke(1f);
        float damageValue = GetDamageByType(context, damage_AT);
        damageValue = ModifyDamageValueByCasterAffinity(context, damageValue);

        foreach (Element element in context.Ability.ElementTypes)
        {
            if (element != Element.None) damageValue = AdjustBasedOnAffinity(context.Target, element, damageValue);
        }
        if (context.Ability.PhysicalType != PhysicalType.None)
        {
            damageValue = AdjustBasedOnArmor(context.Target, context.Ability.PhysicalType, damageValue);
        }
        AdjustForOverValue(context.Target, AttributeType.Overshield, AttributeType.MaxHitpoints, AttributeType.CurrentHitpoints, -damageValue);
        if (specialAbilityAttribute == SpecialAbilityAttribute.Syphon)
            AdjustForOverValue(context.Target, AttributeType.Overshield, AttributeType.MaxHitpoints, AttributeType.CurrentHitpoints, damageValue);

        return damageValue;
    }

    private static float GetDamageByType(EffectContext context, Damage_AT damage_AT)
    {
        LivingBeing target = context.Target;
        if (damage_AT.ValueType == ValueType.Flat) return context.Damage;
        if (damage_AT.ValueType == ValueType.Percentage) return context.Damage / 100f * target.GetAttribute(AttributeType.MaxHitpoints);
        else return context.Damage * target.GetAttribute(AttributeType.MaxHitpoints) / (target.GetAttribute(AttributeType.CurrentHitpoints) * 2);
    }

    private static float ApplyHeal(EffectContext context)
    {
        if (context.Heal <= 0) return 0;

        LivingBeing target = context.Target;
        float newHP = Mathf.Min(context.Heal + target.GetAttribute(AttributeType.CurrentHitpoints), target.GetAttribute(AttributeType.MaxHitpoints));
        target.SetAttribute(AttributeType.CurrentHitpoints, newHP);
        return newHP;
    }

    private static float ApplyTempChange(EffectContext context, TempAttrChange tempAttr)
    {
        LivingBeing target = context.Target;
        float changeValue = tempAttr.Value;
        if (tempAttr is TempAttrDecrease_AT) changeValue = -changeValue; // set to negative if it decreases
        if (tempAttr.ResourceAttribute == AttributeType.CurrentHitpoints || tempAttr.ResourceAttribute == AttributeType.MaxHitpoints)
        {
            if (context.Ability.ElementTypes.Count > 0) changeValue = AdjustBasedOnAffinity(target, context.Ability.ElementTypes[0], changeValue);
            if (context.Ability.PhysicalType != PhysicalType.None) changeValue = AdjustBasedOnArmor(target, context.Ability.PhysicalType, changeValue);
        }

        if (tempAttr.ResourceAttribute != AttributeType.None) ApplyTempAttribute(context, tempAttr.ResourceAttribute, changeValue);
        if (tempAttr.PhysicalResistance != PhysicalType.None) AddModifier(context, StatKey.Physical(tempAttr.PhysicalResistance), changeValue);
        if (tempAttr.ElementalAffinity != Element.None) AddModifier(context, StatKey.Affinity(tempAttr.ElementalAffinity), changeValue);
        if (tempAttr.MovementAttribute != MovementAttributes.None && target.movementScript != null)
            AddModifier(context, StatKey.Movement(tempAttr.MovementAttribute), changeValue);

        return changeValue;
    }

    private static void ApplyTempAttribute(EffectContext context, AttributeType attribute, float changeValue)
    {
        if (attribute == AttributeType.MaxHitpoints || attribute == AttributeType.MaxPower)
        {
            AddModifier(context, StatKey.Attribute(attribute), changeValue);
            return;
        }

        // Pools (hitpoints, power, overshield) are spent and refilled, so they can't be a modifier: the change is made
        // now and what was actually changed is given back when the duration ends, unless the target died meanwhile.
        LivingBeing target = context.Target;
        float before = target.GetAttribute(attribute);
        target.ChangeAttribute(attribute, changeValue);
        float applied = target.GetAttribute(attribute) - before;
        if (applied == 0) return;
        target.Modifiers.Schedule(context.Duration, context.Holder, () =>
        {
            if (target != null && !target.Dead) target.ChangeAttribute(attribute, -applied);
        });
    }

    private static void AddModifier(EffectContext context, StatKey key, float value)
    {
        context.Target.Modifiers.Add(key, value, context.Ability, context.Duration, context.Holder);
    }

    private static float ApplyDamageOverTime(EffectContext context)
    {
        if (context.DamageOverTime == 0) return 0;

        float damageValue = -context.DamageOverTime;
        damageValue = ModifyDamageValueByCasterAffinity(context, damageValue);

        foreach (Element element in context.Ability.ElementTypes)
        {
            PhysicalType physical = context.Ability.PhysicalType;
            if (element != Element.None) damageValue = AdjustBasedOnAffinity(context.Target, element, damageValue); // damage value is opposite?
            if (physical != PhysicalType.None) damageValue = AdjustBasedOnArmor(context.Target, physical, damageValue);
        }
        ApplyOverTime(context, damageValue);

        return damageValue;
    }

    /// <summary>Damage (negative) or healing (positive) per regeneration tick, for the ability's duration.</summary>
    private static void ApplyOverTime(EffectContext context, float changeValue)
    {
        if (changeValue == 0) return;
        AddModifier(context, StatKey.Regeneration(AttributeType.CurrentHitpoints), changeValue);
    }

    #endregion

    #region modify resistable damages
    private static float AdjustBasedOnAffinity(LivingBeing target, Element element, float damageValue)
    {
        float relevantAffinity = target.GetAffinityValue(element);
        if (relevantAffinity > 0)
        {
            damageValue -= damageValue * relevantAffinity / 100; //new value equals old value, plus old value times relevant affinity converted into percentage
        }
        return damageValue;
    }

    private static float AdjustBasedOnArmor(LivingBeing target, PhysicalType physical, float value)
    {
        float relevantResistance = target.GetPhysicalResistance(physical);
        if (target.SE_Handler != null)
            relevantResistance -= target.SE_Handler.GetStatusEffectValue(StatusEffectType.Dissolving) * 25; // magic number for effect of acid status effect where does it belog?
        if (relevantResistance > 0)
        {
            value -= value * relevantResistance / 100;
            //new value equals old value, plus old value times relevant affinity converted into percentage
        }
        return value;
    }

    private static float ModifyDamageValueByCasterAffinity(EffectContext context, float changeValue)
    {
        if (context.Ability.ElementTypes.Count == 0) return changeValue;
        float damageModifier = Math.Max(MinDamageScalar, context.Caster.GetAffinity(context.Ability.ElementTypes[0]) / AffinityDamageScalar);
        return changeValue * damageModifier;
    }

    private static void AdjustForOverValue(LivingBeing target, AttributeType attributeTypeTempMax, AttributeType attributeTypeMax, AttributeType typeCurrentValue, float changeValue)
    {
        float max = target.GetAttribute(attributeTypeMax);
        float tempMax = target.GetAttribute(attributeTypeTempMax);
        float currentValue = target.GetAttribute(typeCurrentValue);

        if (changeValue < 0 && tempMax > 0) // if damage is being calculated and one has overshield
        {
            if (tempMax + changeValue <= 0) // if the damage is more than the shield
            {
                target.SetAttribute(AttributeType.CurrentHitpoints, currentValue + changeValue - tempMax);

                target.SetAttribute(attributeTypeTempMax, 0); // set overshield to 0
            }
            else
                target.SetAttribute(attributeTypeTempMax, tempMax + changeValue); // otherwise lower overshield value by the damage
        }
        else
        {
            if (changeValue + currentValue >= max)
            {
                target.SetAttribute(AttributeType.CurrentHitpoints, max);
            }
            else
            {
                if (changeValue < -10 && target.audioHandler != null)
                {
                    PlayCreatureDamagedSound(changeValue, target);
                }
                target.SetAttribute(AttributeType.CurrentHitpoints, target.GetAttribute(AttributeType.CurrentHitpoints) + changeValue);
            }
        }
    }
    #endregion

    #region sound methods
    private static void PlayImpactSound(Ability ability, LivingBeing target)
    {
        if (ability.Sounds != null && ability.Sounds.ImpactSounds.Length != 0 && target.audioHandler != null)
        {
            target.audioHandler.PlayAbilityImpactSound(ability);
        }
    }
    private static void PlayCreatureDamagedSound(float DamageValue, LivingBeing target)
    {
        target.StartCoroutine(target.audioHandler.CreatureDamagedSound(DamageValue));
    }
    #endregion
}
