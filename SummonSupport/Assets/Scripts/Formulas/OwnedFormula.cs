using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Formula at work for one player: its rarity, and what it has to remember during the game. A Party Formula has one
/// for each player. Every machine has its own copies; what they remember is used only on the machine that runs the hook,
/// and starts anew when the player's character is loaded.
/// </summary>
public class OwnedFormula
{
    public Formula_SO Formula { get; }
    public FormulaRarity Rarity { get; }
    /// <summary>The player it works for.</summary>
    public PlayerStats Player { get; }

    /// <summary>For the Formula to count with: casts, uses left...</summary>
    public int Counter;

    private readonly List<MinionStats> minions = new();
    private LivingBeing marked;
    private float markedUntil;

    public OwnedFormula(Formula_SO formula, FormulaRarity rarity, PlayerStats player)
    {
        Formula = formula;
        Rarity = rarity;
        Player = player;
    }

    /// <summary>The amount as the text shows it.</summary>
    public float Amount => Formula.AmountAt(Rarity);
    /// <summary>The amount as a share: 0.25 for 25%.</summary>
    public float Share => Amount / 100f;

    /// <summary>Whether this machine is the player's own, which runs their crafting and their inventory.</summary>
    public bool IsLocal => Player == PlayerStats.Instance;

    /// <summary>The player's minions that stand. The list is reused by the next call.</summary>
    public List<MinionStats> StandingMinions()
    {
        NetworkCreature.CollectMinionsOf(Player, minions);
        minions.RemoveAll(minion => minion.Dead);
        return minions;
    }

    /// <summary>The player's standing minion nearest to a place, within the range; null if there is none.</summary>
    public MinionStats NearestMinion(Vector3 place, float range, LivingBeing except = null)
    {
        MinionStats nearest = null;
        float nearestSqr = range * range;
        foreach (MinionStats minion in StandingMinions())
        {
            float sqr = (minion.transform.position - place).sqrMagnitude;
            if (minion == except || sqr > nearestSqr) continue;
            nearest = minion;
            nearestSqr = sqr;
        }
        return nearest;
    }

    /// <summary>Host or offline: puts a percentage on a stat of each of the player's standing minions; 0 takes it off.</summary>
    public void SetMinionPercent(StatKey key, float share)
    {
        foreach (MinionStats minion in StandingMinions()) SetPercent(minion, key, share);
    }

    /// <summary>Marks a being for a while, instead of the one marked before.</summary>
    public void Mark(LivingBeing being, float seconds)
    {
        marked = being;
        markedUntil = Time.time + seconds;
    }

    public bool IsMarked(LivingBeing being) => being != null && being == marked && Time.time < markedUntil;

    /// <summary>Host or offline: sets the percentage this Formula puts on a stat of the player or one of their minions; 0 takes it off.</summary>
    public void SetPercent(LivingBeing being, StatKey key, float share) => being.Modifiers.SetPercent(key, share, this);

    /// <summary>Host or offline: takes back everything it put on stats, once it no longer works for the player.</summary>
    public void EndStatChanges()
    {
        if (Player != null) Player.Modifiers.RemoveSource(this);
        NetworkCreature.CollectMinionsOf(Player, minions);
        foreach (MinionStats minion in minions) minion.Modifiers.RemoveSource(this);
        foreach (GuardStats guard in GuardStats.All) guard.Modifiers.RemoveSource(this);
        foreach (VillagerStats villager in VillagerStats.All) villager.Modifiers.RemoveSource(this);
    }
}
