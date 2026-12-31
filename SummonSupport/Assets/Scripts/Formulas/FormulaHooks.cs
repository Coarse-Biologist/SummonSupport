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
    public static float DamageDealtScale(LivingBeing caster, LivingBeing target)
    {
        float bonus = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) bonus += owned.Formula.DamageDealtBonus(owned, caster, target);
        return Mathf.Max(0f, 1f + bonus);
    }

    /// <summary>What is left of a hit on a player once others took their part of it.</summary>
    public static float HarmLeft(LivingBeing target, float harm)
    {
        if (target is not PlayerStats) return harm;
        float takenOver = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(target)) takenOver += owned.Formula.HarmTakenOver(owned, harm);
        return Mathf.Max(0f, harm - takenOver);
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

    #region Casting (the caster's own machine)
    /// <summary>What share of its cost the caster's next use of the ability takes.</summary>
    public static float CastPriceShare(LivingBeing caster, Ability ability)
    {
        if (caster is not PlayerStats) return 1f;
        float discount = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) discount += owned.Formula.CastDiscount(owned, ability);
        return Mathf.Clamp01(1f - discount);
    }

    public static void Cast(LivingBeing caster, Ability ability)
    {
        if (caster is not PlayerStats) return;
        foreach (OwnedFormula owned in PlayerFormulas.Of(caster)) owned.Formula.OnCast(owned, ability);
    }
    #endregion

    #region The bench (the local player)
    /// <summary>What share of its price the local player's next craft costs.</summary>
    public static float CraftPriceShare()
    {
        float discount = 0f;
        foreach (OwnedFormula owned in PlayerFormulas.Of(PlayerStats.Instance)) discount += owned.Formula.CraftDiscount(owned);
        return Mathf.Clamp01(1f - discount);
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
