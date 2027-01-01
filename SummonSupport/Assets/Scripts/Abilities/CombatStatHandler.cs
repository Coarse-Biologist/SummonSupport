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

    /// <summary>A hit took this much from a target (overshield and hitpoints): its caster (may be null), the target, the amount. Host or offline; damage over time is not in it.</summary>
    public static event Action<LivingBeing, LivingBeing, float> HitDealt;

    /// <summary>One application of an effect package, with the values after mods.</summary>
    private sealed class EffectContext
    {
        public Ability Ability;
        public LivingBeing Caster;
        public LivingBeing Target;
        /// <summary>If set, lasting effects last while it holds the target and end when it lets go (e.g. the aura that applied them).</summary>
        public IEffectHolder Holder;
        public List<StatusEffects> StatusEffects;
        public float Damage;
        public float DamageOverTime;
        public float Heal;
        public float HealOverTime;
        /// <summary>The pools Heal and HealOverTime refill (hitpoints or power).</summary>
        public AttributeType HealResource;
        public AttributeType HealOverTimeResource;
        public float Duration;
    }

    private static void RecordAttacker(LivingBeing caster, LivingBeing target)
    {
        if (caster == null || !target.TryGetComponent(out NetworkCreature enemy)) return;
        if (caster.TryGetComponent(out NetworkPlayer player) && player.IsSpawned) enemy.RecordAttacker(player.OwnerClientId);
        // A minion's hits count as its crafter's, so the crafter gets the final-hit XP bonus.
        else if (caster is MinionStats && caster.TryGetComponent(out NetworkCreature minion) && minion.IsSpawned) enemy.RecordAttacker(minion.CrafterClientId);
    }

    /// <param name="holder">Optional: the package's lasting effects last while it holds the target instead of for the ability's duration.</param>
    /// <param name="applyMods">False for the listed values only: when the ability's mods belong to another ability of the same cast, which applies them.</param>
    /// <param name="applyStatusEffects">False for a hit that adds no status effect stacks (see Beam).</param>
    public static void HandleEffectPackage(Ability ability, LivingBeing caster, LivingBeing target, EffectPackage effectPackage, IEffectHolder holder = null, bool applyMods = true, bool applyStatusEffects = true)
    {
        // Every machine replays every cast (see NetworkCombatant), but only the host's copy changes networked beings.
        // Clients' copies of the ability are visual only.
        if (NetworkSession.IsOnline && target.TryGetComponent(out NetworkObject targetObject) && targetObject.IsSpawned)
        {
            if (!NetworkManager.Singleton.IsServer) return;
            RecordAttacker(caster, target);
        }

        // The fallen take and are healed by nothing: they are resurrected (Revivable).
        if (target.Dead) return;

        EffectContext context = CreateContext(ability, caster, target, effectPackage, holder, applyMods);

        PlayImpactSound(ability, target);

        // A parried hit does nothing to its target and comes back at its attacker.
        if (TryReflect(context, effectPackage.Damage)) return;

        BurnMeleeAttacker(context);
        // Rock armor (earth buff) takes the whole hit: no damage, damage over time, debuffs or lowered stats.
        if (IsHarmful(context) && target.SE_Handler != null && target.SE_Handler.TryBlockHit()) return;

        ApplyHeal(context);

        ApplyDamageOverTime(context);

        if (context.HealOverTime > 0 && Heals(context.Target, context.HealOverTimeResource))
        {
            FormulaHooks.Healed(context.Caster, context.Target, context.HealOverTimeResource, context.HealOverTime, context.Duration);
            ApplyOverTime(context, context.HealOverTimeResource, context.HealOverTime);
        }

        ApplyDamage(context, effectPackage.Damage, effectPackage.SpecialAbilityAttribute);

        if (applyStatusEffects) ApplyStatusEffects(context);

        foreach (TempAttrIncrease_AT tempChange in effectPackage.AttributeUp)
            ApplyTempChange(context, tempChange);

        foreach (TempAttrDecrease_AT tempChange in effectPackage.AttributeDown)
            ApplyTempChange(context, tempChange);
    }

    private static EffectContext CreateContext(Ability ability, LivingBeing caster, LivingBeing target, EffectPackage effectPackage, IEffectHolder holder, bool applyMods)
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
            HealResource = effectPackage.Heal.Resource,
            HealOverTimeResource = effectPackage.HealOverTime.Resource,
            Duration = ability.EffectSeconds
        };

        int boughtDamage = 0;
        // Mods are the players' (see ResolvedAbility), so enemies' abilities don't get them.
        if (applyMods)
        {
            ResolvedAbility mods = ResolvedAbility.For(ability, caster);
            // The debuffs and extra damage bought for an attack are for those it hits, not for what it does to its caster.
            bool onCaster = caster == target;
            foreach (StatusEffects bought in ResolvedAbility.StatusEffectsFor(ability, caster))
                if (!onCaster || bought.Category != StatusEffectCategory.Debuff) context.StatusEffects.Add(bought);
            if (!onCaster)
            {
                boughtDamage = mods.Damage;
                context.DamageOverTime += mods.DamageOverTime;
            }
            // And the healing bought for an attack is for its caster, not for those it hits.
            if (onCaster || ability.AbilityTypeTag != AbilityTypeTag.DebuffsTarget)
            {
                context.Heal += mods.Heal;
                context.HealOverTime += mods.HealOverTime;
            }
            context.Duration = mods.DurationOf(context.Duration);
        }
        context.Damage = ability.DamageTo(target, context.Damage, boughtDamage);
        if (caster != null)
        {
            float scale = caster.DamageScale * Mathf.Max(0f, caster.Modifiers.Apply(StatKey.Combat(CombatStat.DamageDealt), 1f));
            context.Damage *= scale;
            context.DamageOverTime *= scale;
            if (caster.SE_Handler != null)
            {
                context.Damage *= caster.SE_Handler.DamageFactor;
                context.DamageOverTime *= caster.SE_Handler.DamageFactor;
            }
            // What the party learned from notes helps everyone on its side, as ability mods do.
            if (Relationships.IsPlayerSide(caster.CharacterTag))
            {
                float damageLearned = PartyLessons.Multiplier(PartyImprovement.Damage);
                float healingLearned = PartyLessons.Multiplier(PartyImprovement.Healing);
                context.Damage *= damageLearned;
                context.DamageOverTime *= damageLearned;
                context.Heal *= healingLearned;
                context.HealOverTime *= healingLearned;
            }
            float formulas = FormulaHooks.DamageDealtScale(caster, target, ability);
            context.Damage *= formulas;
            context.DamageOverTime *= formulas;
            float healingFormulas = FormulaHooks.HealingScale(caster, ability);
            context.Heal *= healingFormulas;
            context.HealOverTime *= healingFormulas;
        }
        return context;
    }

    private static bool IsHarmful(EffectContext context) => context.Damage > 0 || context.DamageOverTime > 0;

    // Whether healing the pool works on the target: hatchlings' hitpoints can't be healed.
    private static bool Heals(LivingBeing target, AttributeType pool) => pool != AttributeType.CurrentHitpoints || target.Healable;

    // Searing (heat buff): a hostile melee attacker that hits the being burns.
    private static void BurnMeleeAttacker(EffectContext context)
    {
        LivingBeing caster = context.Caster;
        LivingBeing target = context.Target;
        if (context.Ability is not MeleeAbility || caster == null || caster.Dead || target.SE_Handler == null || !target.SE_Handler.Searing) return;
        if (Relationships.Between(target, caster) != Relation.Hostile) return;
        TakeEnvironmentalDamage(caster, Element.Heat, BalanceSettings_SO.Current.SearingBurnDamage);
    }

    // A being that parries (CombatStat.DamageReflected) sends a hostile hit back, so many times over. The attacker's own
    // resistances don't help it: its element would often be the one it is immune to.
    private static bool TryReflect(EffectContext context, Damage_AT damage)
    {
        LivingBeing target = context.Target, attacker = context.Caster;
        float times = target.Modifiers.Sum(StatKey.Combat(CombatStat.DamageReflected));
        if (times <= 0f || !IsHarmful(context) || attacker == null || attacker.Dead) return false;
        if (Relationships.Between(attacker, target) != Relation.Hostile) return false;

        if (context.DamageOverTime > 0)
            attacker.Modifiers.Add(StatKey.Regeneration(AttributeType.CurrentHitpoints),
                -ModifyDamageValueByCasterAffinity(context, context.DamageOverTime) * times, context.Ability, context.Duration);
        RecordAttacker(target, attacker);
        if (context.Damage > 0) DealHarm(target, attacker, PhysicalType.None, ModifyDamageValueByCasterAffinity(context, GetDamageByType(context, damage)) * times);
        return true;
    }

    private static void ApplyStatusEffects(EffectContext context)
    {
        if (context.StatusEffects.Count == 0 || context.Target.SE_Handler == null) return;
        foreach (StatusEffects status in context.StatusEffects)
        {
            int stacks = FormulaHooks.StatusStacks(context.Caster, status);
            float duration = status.Duration * FormulaHooks.StatusDurationScale(context.Caster, status);
            for (int i = 0; i < stacks; i++) context.Target.SE_Handler.AlterStatusEffectList(status, true, context.Caster, duration);
        }
    }

    #region Damage, heal, temporary attributes and damage over time
    private static float ApplyDamage(EffectContext context, Damage_AT damage_AT, SpecialAbilityAttribute specialAbilityAttribute = SpecialAbilityAttribute.None)
    {
        if (context.Damage <= 0) return 0;

        float harm = ModifyDamageValueByCasterAffinity(context, GetDamageByType(context, damage_AT));
        // Armor comes after the overshield (see TakeDamage), which has resistances of its own.
        harm = MitigateElements(context.Target, context.Ability, harm);
        // Below zero, the target thrives on the element (affinity over 100): the hit heals it.
        if (harm < 0)
        {
            Restore(context.Target, AttributeType.CurrentHitpoints, -harm);
            return harm;
        }

        harm = FormulaHooks.HarmLeft(context.Target, context.Ability, harm);
        // Whoever is tethered to the target takes a share of the hit in its place.
        LivingBeing sharer = Tether.SharerOf(context.Target, out float share);
        if (sharer != null)
        {
            DealHarm(context.Caster, sharer, context.Ability.PhysicalType, harm * share);
            harm *= 1f - share;
        }
        float dealt = DealHarm(context.Caster, context.Target, context.Ability.PhysicalType, harm);
        // Syphon gives the caster what was actually taken from the target.
        if (specialAbilityAttribute == SpecialAbilityAttribute.Syphon && context.Caster != null && !context.Caster.Dead)
            Restore(context.Caster, AttributeType.CurrentHitpoints, dealt);

        return harm;
    }

    // One hit's harm, after elemental mitigation, with everything that follows from being hit. Returns how much was taken.
    private static float DealHarm(LivingBeing attacker, LivingBeing target, PhysicalType physical, float harm)
    {
        bool stood = !target.Dead;
        float dealt = TakeDamage(target, physical, harm);
        HitDealt?.Invoke(attacker, target, dealt);
        if (stood && target.Dead) FormulaHooks.Defeated(attacker, target);
        if (dealt > 0) FormulaHooks.HitDealt(attacker, target);
        FormulaHooks.HitTaken(target, attacker);
        return dealt;
    }

    private static float GetDamageByType(EffectContext context, Damage_AT damage_AT)
    {
        LivingBeing target = context.Target;
        float max = target.GetAttribute(AttributeType.MaxHitpoints);
        if (damage_AT.ValueType == ValueType.Flat) return context.Damage;
        if (damage_AT.ValueType == ValueType.Percentage) return context.Damage / 100f * max;
        // Hits harder the more hurt the target is; at least 1 hitpoint left, so a dying target doesn't divide by zero.
        return context.Damage * max / (Mathf.Max(1f, target.GetAttribute(AttributeType.CurrentHitpoints)) * 2);
    }

    private static float ApplyHeal(EffectContext context)
    {
        if (context.Heal <= 0 || !Heals(context.Target, context.HealResource)) return 0;
        FormulaHooks.Healed(context.Caster, context.Target, context.HealResource, context.Heal, 0f);
        return Restore(context.Target, context.HealResource, context.Heal);
    }

    private static float ApplyTempChange(EffectContext context, TempAttrChange tempAttr)
    {
        LivingBeing target = context.Target;
        float changeValue = tempAttr.Value;
        if (tempAttr is TempAttrDecrease_AT) changeValue = -changeValue; // set to negative if it decreases
        // Affinity and armor protect against lowered hitpoints; they never weaken a buff.
        bool hitpoints = tempAttr.ResourceAttribute == AttributeType.CurrentHitpoints || tempAttr.ResourceAttribute == AttributeType.MaxHitpoints;
        if (hitpoints && changeValue < 0) changeValue = -Mitigate(target, context.Ability, -changeValue);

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
        // An added overshield brings its caster's armor (see LivingBeing.GetOvershieldResistance).
        if (attribute == AttributeType.Overshield && applied > 0)
        {
            target.BlendOvershieldResistances(context.Caster, before, applied);
            object shield = target.AddOvershieldLayer(applied);
            target.Modifiers.Schedule(context.Duration, context.Holder, () =>
            {
                if (target != null) target.EndOvershieldLayer(shield);
            });
            return;
        }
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
        if (context.DamageOverTime <= 0) return 0;

        float harm = ModifyDamageValueByCasterAffinity(context, context.DamageOverTime);
        float damagePerTick = -Mitigate(context.Target, context.Ability, harm);
        ApplyOverTime(context, AttributeType.CurrentHitpoints, damagePerTick);

        return damagePerTick;
    }

    /// <summary>Loss (negative) or gain (positive) of a pool (hitpoints or power) per regeneration tick, for the ability's duration.</summary>
    private static void ApplyOverTime(EffectContext context, AttributeType resource, float changeValue)
    {
        if (changeValue == 0) return;
        AddModifier(context, StatKey.Regeneration(resource), changeValue);
    }

    #endregion

    #region modify resistable damages
    /// <summary>
    /// The one rule for how much of a harmful amount (damage, damage over time, lowered hitpoints) gets through:
    /// each of the ability's elements is reduced by the target's affinity to it, then its physical type by the target's armor.
    /// </summary>
    /// <param name="harm">The amount of harm, as a positive number.</param>
    private static float Mitigate(LivingBeing target, Ability ability, float harm)
    {
        harm = MitigateElements(target, ability, harm);
        if (ability != null && ability.PhysicalType != PhysicalType.None) harm = AdjustBasedOnArmor(target, ability.PhysicalType, harm);
        return harm;
    }

    /// <summary>The first half of <see cref="Mitigate"/>: each of the ability's elements reduced by the target's affinity to it.</summary>
    private static float MitigateElements(LivingBeing target, Ability ability, float harm)
    {
        if (harm <= 0 || ability == null) return harm;
        foreach (Element element in ability.ElementTypes)
        {
            if (element != Element.None) harm = AdjustBasedOnAffinity(target, element, harm);
        }
        return harm;
    }

    private static float AdjustBasedOnAffinity(LivingBeing target, Element element, float damageValue)
    {
        float scale = ResistanceDamageScale(target.GetAffinityValue(element));
        // Once a hit heals (an earlier element over 100 affinity), further elements scale how much, never flip it back.
        return damageValue >= 0 ? damageValue * scale : damageValue * Mathf.Abs(scale);
    }

    /// <summary>
    /// What share of a hit gets through a resistance (affinity or armor): each point takes away one percent, so 100 stops it.
    /// Above 100 the share is negative: elemental hits heal a target with that much affinity (armor stops at 0).
    /// </summary>
    public static float ResistanceDamageScale(float resistance) => resistance > 0 ? 1f - resistance / 100f : 1f;

    /// <summary>
    /// Harm from the world rather than an ability (a lava pool, say): reduced by the target's affinity to the element,
    /// then taken like a hit. Host or offline. Returns how much was taken.
    /// </summary>
    public static float TakeEnvironmentalDamage(LivingBeing target, Element element, float harm) =>
        TakeDamage(target, PhysicalType.None, element == Element.None ? harm : AdjustBasedOnAffinity(target, element, harm));

    /// <summary>
    /// How much a caster's affinity in an ability's first element scales its damage: affinity / AffinityForFullElementalDamage,
    /// never below MinElementalDamageScale (balance settings).
    /// </summary>
    public static float CasterAffinityDamageScale(float casterAffinity)
    {
        BalanceSettings_SO balance = BalanceSettings_SO.Current;
        return Math.Max(balance.MinElementalDamageScale, casterAffinity / balance.AffinityForFullElementalDamage);
    }

    private static float AdjustBasedOnArmor(LivingBeing target, PhysicalType physical, float value)
    {
        float relevantResistance = target.GetPhysicalResistance(physical);
        if (target.SE_Handler != null)
            relevantResistance -= target.SE_Handler.GetStatusEffectValue(StatusEffectType.Dissolving) * BalanceSettings_SO.Current.DissolvingArmorPerStack;
        if (value <= 0) return value; // armor only stops harm; it doesn't change healing from an element
        return value * Mathf.Max(0f, ResistanceDamageScale(relevantResistance)); // at most full protection, never healing
    }

    private static float ModifyDamageValueByCasterAffinity(EffectContext context, float changeValue)
    {
        if (context.Caster == null || context.Ability.ElementTypes.Count == 0 || !context.Ability.ScalesWithAffinity) return changeValue;
        return changeValue * CasterAffinityDamageScale(context.Caster.GetAffinity(context.Ability.ElementTypes[0]));
    }

    /// <summary>
    /// Takes a hit (after elemental mitigation) from the overshield first, which its own resistances reduce, and what the
    /// overshield doesn't stop from the hitpoints, which the target's armor reduces. Returns how much was taken in total.
    /// </summary>
    private static float TakeDamage(LivingBeing target, PhysicalType physical, float harm)
    {
        if (harm <= 0) return 0;
        float shield = target.GetAttribute(AttributeType.Overshield);
        float fromShield = 0;
        if (shield > 0)
        {
            float scale = physical == PhysicalType.None ? 1f : Mathf.Max(0f, ResistanceDamageScale(target.GetOvershieldResistance(physical)));
            // The share of the hit the overshield stops: all of it, unless the overshield breaks.
            float stopped = scale > 0 ? Mathf.Min(harm, shield / scale) : harm;
            fromShield = Mathf.Min(shield, stopped * scale);
            harm -= stopped;
            target.SetAttribute(AttributeType.Overshield, shield - fromShield);
        }
        if (physical != PhysicalType.None) harm = AdjustBasedOnArmor(target, physical, harm);

        float current = target.GetAttribute(AttributeType.CurrentHitpoints);
        float fromHitpoints = Mathf.Min(current, Mathf.Max(0f, harm));
        if (fromHitpoints > 0)
        {
            if (fromHitpoints > 10 && target.audioHandler != null) PlayCreatureDamagedSound(-fromHitpoints, target);
            target.SetAttribute(AttributeType.CurrentHitpoints, current - fromHitpoints);
        }
        return fromShield + fromHitpoints;
    }

    /// <summary>Refills a pool (CurrentHitpoints or CurrentPower) up to its maximum. Returns how much was restored.</summary>
    public static float Restore(LivingBeing target, AttributeType resource, float amount)
    {
        if (amount <= 0) return 0;
        AttributeType maximum = resource == AttributeType.CurrentPower ? AttributeType.MaxPower : AttributeType.MaxHitpoints;
        float current = target.GetAttribute(resource);
        float restored = Mathf.Min(amount, Mathf.Max(0f, target.GetAttribute(maximum) - current));
        if (restored > 0) target.SetAttribute(resource, current + restored);
        return restored;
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
