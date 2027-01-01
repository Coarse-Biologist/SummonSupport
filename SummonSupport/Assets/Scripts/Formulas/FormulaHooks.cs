using UnityEngine;

/// <summary>
/// Where the game asks a player's Formulas, one method for each question or event. Their rules are here, once:
/// bonuses add up, so their order never matters, and limits come last.
///
/// What a Formula causes calls no hook again: Formulas act through CombatStatHandler.Restore, TakeEnvironmentalDamage and
/// StatModifiers, which call none. Only a minion's fall does, and that happens once.
/// </summary>
public static class FormulaHooks
{
    #region Fighting (host or offline)
    /// <summary>What to multiply the damage of a hit, or of damage over time as it starts, by.</summary>
    public static float DamageDealtScale(LivingBeing caster, LivingBeing target, Ability ability)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) bonus += owned.Formula.DamageDealtBonus(owned, caster, target, ability);
        return Mathf.Max(0f, 1f + bonus);
    }

    /// <summary>What to multiply a heal, or a heal over time as it starts, by.</summary>
    public static float HealingScale(LivingBeing healer, Ability ability)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(healer)) bonus += owned.Formula.HealingBonus(owned, healer, ability);
        return Mathf.Max(0f, 1f + bonus);
    }

    /// <summary>How many times a status effect lands at once; 0 if it doesn't.</summary>
    public static int StatusStacks(LivingBeing caster, StatusEffects status)
    {
        int stacks = 1;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster))
        {
            if (owned.Formula.BlocksStatus(owned, status)) return 0;
            stacks += owned.Formula.ExtraStatusStacks(owned, status);
        }
        return stacks;
    }

    /// <summary>What to multiply a status effect's duration by.</summary>
    public static float StatusDurationScale(LivingBeing caster, StatusEffects status)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) bonus += owned.Formula.StatusDurationBonus(owned, status);
        return Mathf.Max(0f, 1f + bonus);
    }

    /// <summary>The harm a hit does to a player, less what others take of it.</summary>
    public static float HarmLeft(LivingBeing target, Ability ability, float harm)
    {
        if (target is not PlayerStats) return harm;
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(target)) bonus += owned.Formula.HarmTakenBonus(owned, ability);
        harm *= Mathf.Max(0f, 1f + bonus);
        float takenOver = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(target)) takenOver += owned.Formula.HarmTakenOver(owned, harm);
        return Mathf.Max(0f, harm - takenOver);
    }

    /// <summary>A hit did damage.</summary>
    public static void HitDealt(LivingBeing dealer, LivingBeing target)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(dealer)) owned.Formula.OnHitDealt(owned, dealer, target);
    }

    /// <summary>A hit struck a being down. The machine of the player who crafted the minion hears of it.</summary>
    public static void Defeated(LivingBeing dealer, LivingBeing target)
    {
        if (dealer is not MinionStats minion || target is not EnemyStats) return;
        if (minion.TryGetComponent(out NetworkCreature creature) && creature.IsSpawned) creature.ShareDefeat();
        else MinionDefeatedEnemy(minion);
    }

    /// <summary>A player was hit by someone.</summary>
    public static void HitTaken(LivingBeing target, LivingBeing attacker)
    {
        if (target is not PlayerStats || attacker == null) return;
        foreach (OwnedFormula owned in PlayerFormulas.Of(target)) owned.Formula.OnHitTaken(owned, attacker);
    }

    /// <summary>An ability of a player or one of their minions heals a target: at once (duration 0), or the amount each regeneration tick for the duration.</summary>
    public static void Healed(LivingBeing healer, LivingBeing target, AttributeType pool, float amount, float duration)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(healer)) owned.Formula.OnHealed(owned, target, pool, amount, duration);
    }

    public static void MinionRevived(MinionStats minion)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(minion)) owned.Formula.OnMinionRevived(owned, minion);
    }

    /// <summary>What to multiply a creature's chance to pick the target by.</summary>
    public static float TargetWeightScale(LivingBeing picker, LivingBeing target)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(picker)) bonus += owned.Formula.TargetWeightBonus(owned, target);
        return Mathf.Max(0f, 1f + bonus);
    }
    #endregion

    /// <summary>Every machine: a minion fell. Effects show everywhere; only the host or an offline game deals damage.</summary>
    public static void MinionDown(MinionStats minion)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(minion)) owned.Formula.OnMinionDown(owned, minion);
    }

    #region What the player and their minions become (the player's own machine)
    /// <summary>One of the local player's minions struck an enemy down.</summary>
    public static void MinionDefeatedEnemy(MinionStats minion)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(minion)) owned.Formula.OnMinionDefeatedEnemy(owned, minion);
    }

    /// <summary>The local player reached a level.</summary>
    public static void LevelledUp(int level)
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) owned.Formula.OnLevelUp(owned, level);
    }
    #endregion

    #region Rules every machine asks
    /// <summary>What a player's affinity counts for: the lowest any Formula says.</summary>
    public static float LimitAffinity(PlayerStats player, Element element, float affinity)
    {
        float limited = affinity;
        foreach (OwnedFormula owned in PlayerFormulas.Of(player)) limited = Mathf.Min(limited, owned.Formula.LimitAffinity(owned, element, affinity));
        return limited;
    }

    /// <summary>Whether a being may have the ability slotted, for all its player's Formulas say; if not, the first one's reason.</summary>
    public static bool AllowsSlot(LivingBeing being, Ability ability, out string reason)
    {
        reason = null;
        foreach (OwnedFormula owned in PlayerFormulas.Of(being))
            if (!owned.Formula.AllowsSlot(owned, being, ability, out reason)) return false;
        return true;
    }

    /// <summary>What to multiply a player's cooldown by.</summary>
    public static float CooldownScale(LivingBeing caster, Ability ability)
    {
        if (caster is not PlayerStats) return 1f;
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) bonus += owned.Formula.CooldownBonus(owned, ability);
        return Mathf.Max(0f, 1f + bonus);
    }
    #endregion

    /// <summary>Host or offline: how many more waves the storm on an element's path has.</summary>
    public static int ExtraWaves(Element element)
    {
        int waves = 0;
        foreach (OwnedFormula owned in PlayerFormulas.OfVillage) waves += owned.Formula.ExtraWaves(owned, element);
        return waves;
    }

    #region Casting (the caster's own machine)
    /// <summary>What share of its cost the caster's next use of the ability takes.</summary>
    public static float CastPriceShare(LivingBeing caster, Ability ability)
    {
        float discount = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) discount += owned.Formula.CastDiscount(owned, caster, ability);
        return Mathf.Max(0f, 1f - discount);
    }

    public static void Cast(LivingBeing caster, Ability ability)
    {
        if (caster is not PlayerStats) return;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) owned.Formula.OnCast(owned, ability);
    }
    #endregion

    #region The bench (the local player)
    /// <summary>What share of its price the local player's next craft costs.</summary>
    public static float CraftPriceShare(CraftKind kind)
    {
        float discount = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) discount += owned.Formula.CraftDiscount(owned, kind);
        return Mathf.Max(0f, 1f - discount);
    }

    /// <summary>What to multiply by what a crafting potential does for a minion of the local player.</summary>
    public static float CraftYieldScale(CraftingPotential potential)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) bonus += owned.Formula.CraftYieldBonus(owned, potential);
        return Mathf.Max(0f, 1f + bonus);
    }

    public static void Crafted()
    {
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) owned.Formula.OnCrafted(owned);
    }

    /// <summary>What to add to the share of its cost that recycling a minion gives back.</summary>
    public static float RecycleBonus()
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) bonus += owned.Formula.RecycleBonus(owned);
        return bonus;
    }
    #endregion
}
