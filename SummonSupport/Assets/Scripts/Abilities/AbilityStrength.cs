using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How strong an ability is, from its own numbers, and what it should cost for that: one rule for every ability, so costs
/// follow strength instead of being set one by one. The tuning (power per point of strength, how many beings an area
/// hits, what a status effect is worth...) is in the balance settings (BalanceSettings_SO, "Ability strength and cost").
///
/// Strength is the harm plus healing one cast can do, assuming an area hits a few beings and counting a bonus for range
/// for each status or attribute effect, and for a teleport to an ally. It uses the listed values: a caster's affinity scales elemental damage in
/// play (CombatStatHandler.CasterAffinityDamageScale), which is the caster's investment, not the ability's price.
/// Beams are rated per second while held, and their cost is per second too. Over-time effects of areas (auras, traps,
/// meteors...) only run while a being is inside, so they count for the seconds a being is assumed to stay there.
/// </summary>
public static class AbilityStrength
{
    /// <summary>What an ability does and what it should cost.</summary>
    public struct Evaluation
    {
        /// <summary>Harm one cast does to one being: direct damage plus damage over time.</summary>
        public float DamagePerTarget;
        /// <summary>Healing one cast gives one being: direct healing plus healing over time.</summary>
        public float HealPerTarget;
        /// <summary>How many beings a cast is assumed to reach.</summary>
        public float Targets;
        public int Effects;
        public bool Ranged, Beam;
        /// <summary>Damage plus healing of one cast (beams: per second), with the area, range, effect and ally teleport bonuses.</summary>
        public float Strength;
        /// <summary>Casts per second at the ability's cooldown (beams: 1).</summary>
        public float CastsPerSecond;
        public float DamagePerSecond, HealPerSecond;
        /// <summary>The power (or hitpoint) cost this strength is worth (beams: per second held).</summary>
        public float SuggestedCost;
    }

    private static BalanceSettings_SO Balance => BalanceSettings_SO.Current;

    public static Evaluation Evaluate(Ability ability)
    {
        Evaluation e = new();
        if (ability == null) return e;

        float damage = 0f, heal = 0f;
        int effects = 0;
        AddOwnAndTriggered(ability, ref damage, ref heal, ref effects, new HashSet<Ability>());

        e.DamagePerTarget = damage;
        e.HealPerTarget = heal;
        e.Effects = effects;
        e.Targets = TargetsReached(ability);
        e.Ranged = ability.Range > Balance.MeleeRange;
        e.Beam = ability is BeamAbility;

        float hits = e.Beam ? 1f / Mathf.Max(0.05f, ((BeamAbility)ability).TickRate) : 1f; // beams: hits per second
        float rangeBonus = e.Ranged ? Balance.RangedStrengthMultiplier : 1f;
        float movement = ability is TeleportAbility && ability.AbilityTypeTag == AbilityTypeTag.BuffsTarget ? Balance.StrengthPerAllyTeleport : 0f;
        e.Strength = ((damage + heal * Balance.HealStrengthMultiplier) * e.Targets * hits + effects * Balance.StrengthPerEffect + movement) * rangeBonus;

        e.CastsPerSecond = e.Beam ? 1f : 1f / Mathf.Max(Balance.FastestCastSeconds, ability.Cooldown);
        e.DamagePerSecond = damage * e.Targets * hits * e.CastsPerSecond;
        e.HealPerSecond = heal * e.Targets * hits * e.CastsPerSecond;
        e.SuggestedCost = SuggestedCost(e.Strength);
        return e;
    }

    /// <summary>The cost a strength is worth: strength x power per point, rounded, at least the minimum cost.</summary>
    public static float SuggestedCost(float strength) =>
        strength <= 0f ? 0f : Mathf.Max(Balance.MinimumAbilityCost, Mathf.Round(strength * Balance.PowerPerStrength));

    /// <summary>
    /// What learning the ability at the bench would cost if it followed strength (a suggestion; the bench charges
    /// Ability.GetCoreCraftingCost): strength x Core Power per point, times the beam multiplier for beams.
    /// </summary>
    public static int SuggestedLearnCost(Evaluation e) =>
        e.Strength <= 0f ? 0 : Mathf.Max(1, Mathf.RoundToInt(StrengthToLearn(e) * Balance.LearnCorePerStrength));

    // Beams are rated per second held, the rest per cast; the beam multiplier makes them comparable for learning.
    private static float StrengthToLearn(Evaluation e) => e.Strength * (e.Beam ? Balance.BeamLearnCostMultiplier : 1);

    /// <summary>The cost the ability should have, from its strength (balance settings).</summary>
    public static float SuggestedCost(Ability ability) => Evaluate(ability).SuggestedCost;

    /// <summary>
    /// How strong each kind of ability a player can craft typically is: the average strength of the abilities of it that
    /// the bench teaches (GameCatalog.CraftableAbilities), beams times their learn cost multiplier. A kind the bench teaches nothing of is not in it.
    /// </summary>
    public static Dictionary<AbilityCategory, float> AverageByCategory()
    {
        Dictionary<AbilityCategory, float> averages = new();
        Dictionary<AbilityCategory, int> counts = new();
        foreach (Ability ability in GameCatalog.Current.CraftableAbilities())
        {
            if (ability.Category == AbilityCategory.None) continue;
            counts.TryGetValue(ability.Category, out int count);
            averages.TryGetValue(ability.Category, out float average);
            counts[ability.Category] = ++count;
            averages[ability.Category] = average + (StrengthToLearn(Evaluate(ability)) - average) / count;
        }
        return averages;
    }

    // The ability's own target and self effects, and those of the abilities it sets off (charges, teleports).
    private static void AddOwnAndTriggered(Ability ability, ref float damage, ref float heal, ref int effects, HashSet<Ability> seen)
    {
        if (ability == null || !seen.Add(ability)) return;
        float tick = Balance.OverTimeTickSeconds;
        float duration = Mathf.Max(0f, ability.Duration);
        float targetDuration = TargetOverTimeSeconds(ability);

        // A charge's own target effects are never applied: what it runs into gets its on-hit ability (ChargeAbilityMono).
        EffectPackage target = ability is ChargeAbility ? null : ability.TargetEffects;
        if (target != null)
        {
            damage += target.Damage.Value + target.DamageOverTime.Value * targetDuration / tick;
            heal += target.Heal.Value + target.HealOverTime.Value * targetDuration / tick;
            effects += CountEffects(target);
        }
        EffectPackage self = ability.SelfEffects;
        if (self != null)
        {
            heal += self.Heal.Value + self.HealOverTime.Value * duration / tick;
            effects += CountEffects(self);
        }

        switch (ability)
        {
            case ChargeAbility charge:
                AddOwnAndTriggered(charge.ActivateOnHit, ref damage, ref heal, ref effects, seen);
                break;
            case TeleportAbility teleport:
                AddOwnAndTriggered(teleport.ActivateOnUse, ref damage, ref heal, ref effects, seen);
                AddOwnAndTriggered(teleport.ActivateOnArrive, ref damage, ref heal, ref effects, seen);
                break;
        }
    }

    /// <summary>
    /// Seconds the ability's over-time effects run on a target: its duration, except for areas, whose effects last while
    /// the target stays inside (Aura, IEffectHolder): the assumed seconds inside, at most the area's duration.
    /// The caster's own effects always last the duration.
    /// </summary>
    public static float TargetOverTimeSeconds(Ability ability)
    {
        if (ability == null) return 0f;
        float duration = Mathf.Max(0f, ability.Duration);
        return AppliedByArea(ability) ? Mathf.Min(duration, Balance.SecondsInsideArea) : duration;
    }

    // Auras and conjured objects that carry an Aura apply their target effects through it.
    private static bool AppliedByArea(Ability ability) => ability switch
    {
        AuraAbility => true,
        ConjureAbility conjure => conjure.ObjectToSpawn != null && conjure.ObjectToSpawn.GetComponentInChildren<Aura>(true) != null,
        _ => false,
    };

    private static int CountEffects(EffectPackage package)
    {
        int count = package.StatusEffects != null ? package.StatusEffects.Count : 0;
        if (package.AttributeUp != null) count += package.AttributeUp.Count;
        if (package.AttributeDown != null) count += package.AttributeDown.Count;
        return count;
    }

    // Areas (auras, conjured traps and meteors, round melee) and piercing or splitting projectiles reach several beings.
    private static float TargetsReached(Ability ability)
    {
        float area = Mathf.Max(1f, Balance.AssumedTargetsInArea);
        switch (ability)
        {
            case AuraAbility:
            case ConjureAbility and not DashAbility:
            case TelegraphAbility:
                return area;
            case MeleeAbility melee:
                return melee.Shape == AreaOfEffectShape.Sphere ? area : 1f;
            case ProjectileAbility projectile:
                return Mathf.Min(area, 1f + Mathf.Max(0, projectile.MaxPierce) + Mathf.Max(0, projectile.MaxSplit));
            case ChargeAbility charge:
                return charge.ActivateOnHit != null ? TargetsReached(charge.ActivateOnHit) : 1f;
            default:
                return 1f;
        }
    }
}
