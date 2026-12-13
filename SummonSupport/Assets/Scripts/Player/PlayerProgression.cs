using System;
using System.Collections.Generic;
using SummonSupportEvents;
using UnityEngine;

/// <summary>
/// A player's experience, level and skill points, and the rewards levels and the alchemy bench give, which change
/// the player's stats (see PlayerStats.Progression).
/// </summary>
[RequireComponent(typeof(PlayerStats))]
public class PlayerProgression : MonoBehaviour
{
    [field: SerializeField] public int CurrentLevel { private set; get; } = 1;
    [field: SerializeField] public float CurrentXP { private set; get; } = 0;
    [field: SerializeField] public float MaxXP { private set; get; } = 100;
    [field: SerializeField] public int SkillPoints { private set; get; } = 100;
    /// <summary>Current or maximum XP changed.</summary>
    public event Action XpChanged;

    private PlayerStats stats;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
    }

    private void OnEnable()
    {
        EventDeclarer.EnemyDefeated?.AddListener(GainXP);
    }

    private void OnDisable()
    {
        EventDeclarer.EnemyDefeated?.RemoveListener(GainXP);
    }

    private void GainXP(LivingBeing defeatedEnemy)
    {
        if (NetworkSession.IsOnline) return;
        GainXP((int)defeatedEnemy.XP_OnDeath);
    }
    public void GainXP(int amount)
    {
        int XpToGain = amount;
        //Debug.Log($"Xp to gain = {XpToGain}");
        while (XpToGain > 0) // While we have enough XP to level up
        {
            CurrentXP += XpToGain;
            if (CurrentXP > MaxXP)
            {
                XpToGain = (int)(CurrentXP - MaxXP);
                CurrentXP = MaxXP;
            }
            else XpToGain = 0;

            if (CurrentXP == MaxXP) LevelUp();
        }

        XpChanged?.Invoke();
    }
    public void SetXp(int xp)
    {
        CurrentXP = xp;
        XpChanged?.Invoke();

    }
    public void SetMaxXp(int xp)
    {
        MaxXP = xp;
        XpChanged?.Invoke();

    }

    private void LevelUp()
    {
        CurrentLevel += 1;
        CurrentXP = 0;
        MaxXP *= 2;
        // The skill point of a level up is one of its rewards (see LevelUpHandler.GetLevelRewards).
        GainLevelRewards(LevelUpHandler.GetLevelRewards(CurrentLevel), Element.None);
        EventDeclarer.PlayerLevelUp?.Invoke(LevelUpHandler.GetLevelRewardString(CurrentLevel));
    }
    public void SetLevel(int level)
    {
        CurrentLevel = level;
    }
    public void SetSkillPoints(int value)
    {
        SkillPoints = value;
    }
    /// <summary>The skill points these bench upgrades cost (see LevelUpHandler.RewardsCostDict).</summary>
    public static int UpgradeCost(Dictionary<LevelRewards, int> upgrades)
    {
        int cost = 0;
        foreach (KeyValuePair<LevelRewards, int> upgrade in upgrades) cost += LevelUpHandler.RewardsCostDict[upgrade.Key] * upgrade.Value;
        return cost;
    }

    /// <summary>Buys bench upgrades with skill points. Buys nothing and returns false if they cost more than the player has.</summary>
    public bool TryBuyUpgrades(Dictionary<LevelRewards, int> upgrades, Element element)
    {
        int cost = UpgradeCost(upgrades);
        if (cost > SkillPoints) return false;
        SkillPoints -= cost;
        GainLevelRewards(upgrades, element);
        return true;
    }

    /// <summary>Grants each reward in the list once (a reward listed twice is granted twice).</summary>
    public void GainLevelRewards(List<LevelRewards> rewards, Element element)
    {
        if (rewards == null) return;
        Dictionary<LevelRewards, int> counts = new();
        foreach (LevelRewards reward in rewards)
            counts[reward] = counts.TryGetValue(reward, out int count) ? count + 1 : 1;
        GainLevelRewards(counts, element);
    }
    /// <summary>
    /// The element the affinity level-up reward goes to: the player's strongest affinity, or with no affinity yet,
    /// the element they know most about, or with no knowledge either, a random element.
    /// </summary>
    private Element GetAffinityRewardElement(Element element)
    {
        //if (element != Element.None) return element;

        int bestKnowledge = 0;
        foreach (SS_Structs.ElementKnowledge entry in stats.Alchemy.Knowledge)
        {
            if (entry.value > bestKnowledge && stats.Affinities.ContainsKey(entry.elementType))
            {
                bestKnowledge = entry.value;
                element = entry.elementType;
            }
        }
        if (element != Element.None) return element;

        List<Element> elements = new();
        foreach (Element candidate in stats.Affinities.Keys)
            if (candidate != Element.None) elements.Add(candidate);
        return elements.Count > 0 ? elements[UnityEngine.Random.Range(0, elements.Count)] : Element.None;
    }


    /// <summary>Grants each reward the given number of times. The one place level-up and bench rewards are applied.</summary>
    public void GainLevelRewards(Dictionary<LevelRewards, int> rewards, Element element)
    {
        if (rewards == null) return;
        foreach (KeyValuePair<LevelRewards, int> reward in rewards)
        {
            int times = reward.Value;
            if (times <= 0) continue;
            switch (reward.Key)
            {
                case LevelRewards.SkillPoint:
                    SkillPoints += times;
                    break;
                case LevelRewards.MaximumHealth:
                    stats.ChangeAttribute(AttributeType.MaxHitpoints, stats.GetBaseAttribute(AttributeType.MaxHitpoints) * times / 100f);
                    stats.RestoreResources();
                    break;
                case LevelRewards.MaximumPower:
                    stats.ChangeAttribute(AttributeType.MaxPower, stats.GetBaseAttribute(AttributeType.MaxPower) * times / 100f);
                    stats.RestoreResources();
                    break;
                case LevelRewards.HealthRegeneration:
                    stats.ChangeHealthRegeneration(times);
                    break;
                case LevelRewards.PowerRegeneration:
                    stats.ChangePowerRegeneration(times);
                    break;
                case LevelRewards.TotalControlllableMinions:
                    stats.AddControllableMinions(times);
                    break;
                case LevelRewards.ElementalAffinity:
                    stats.ChangeAffinity(element, 10 * times);
                    break;
                default:
                    Debug.LogWarning($"There is no behavior implimented for the level up reward {reward.Key}");
                    break;
            }
        }
    }
}
