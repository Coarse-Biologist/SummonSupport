using System;
using System.Collections.Generic;
using UnityEngine;

public static class LevelUpHandler
{

    /// <summary>Times the player's level: the most Core Power an ability the bench offers may cost (balance settings).</summary>
    public static int CraftingPowerScalar => BalanceSettings_SO.Current.BenchCorePerPlayerLevel;
    /// <summary>Affinity one ElementalAffinity reward gives to its element.</summary>
    public const int AffinityPerReward = 10;
    /// <summary>Knowledge one ElementalKnowledge reward gives to its element.</summary>
    public const int KnowledgePerReward = 5;
    /// <summary>Resistance one PhysicalResistance reward gives to its physical type.</summary>
    public const int PhysicalResistancePerReward = 5;
    public static Dictionary<int, List<LevelRewards>> LevelRewardsDict = new()
    {
        {2, new (){LevelRewards.SkillPoint}},
        {3, new(){LevelRewards.SkillPoint, LevelRewards.MaximumHealth}},
        {4, new(){LevelRewards.SkillPoint, LevelRewards.MaximumPower}},
        {5, new(){LevelRewards.SkillPoint, LevelRewards.TotalControlllableMinions, LevelRewards.HealthRegeneration}},
        {6, new(){LevelRewards.SkillPoint, LevelRewards.PowerRegeneration}},
        {7, new(){LevelRewards.SkillPoint, LevelRewards.ElementalAffinity}},

    };

    public static Dictionary<LevelRewards, string> RewardsDescriptionDict = new()
    {
    {LevelRewards.SkillPoint, "+1 Skill-point!"},
    {LevelRewards.MaximumHealth, "+1% Maximum health!"},
    {LevelRewards.MaximumPower, "+1% Maximum power!"},
    {LevelRewards.HealthRegeneration, "+1 HP per second!"},
    {LevelRewards.PowerRegeneration, "+1 Power per second!"},
    {LevelRewards.ElementalAffinity, $"+{AffinityPerReward} Elemental affinity"},
    {LevelRewards.ElementalKnowledge, $"+{KnowledgePerReward} Elemental knowledge"},
    {LevelRewards.PhysicalResistance, $"+{PhysicalResistancePerReward} Physical resistance"},
    {LevelRewards.AbilitySlot, "+1 Ability slot"},
    {LevelRewards.TotalControlllableMinions, "+1 controllable Minions"},
    };

    /// <summary>Skill points one of these upgrades costs at the bench (balance settings; 0 means it is not sold there).</summary>
    public static int UpgradeCost(LevelRewards reward) => BalanceSettings_SO.Current.PlayerUpgradeCost(reward);

    /// <summary>The upgrades the bench sells (those with a cost above 0 in the balance settings).</summary>
    public static IEnumerable<LevelRewards> PurchasableUpgrades
    {
        get
        {
            foreach (LevelRewards reward in Enum.GetValues(typeof(LevelRewards)))
                if (UpgradeCost(reward) > 0) yield return reward;
        }
    }

    /// <summary>The choice a reward needs from the player (which element, which physical type), or None.</summary>
    public static LevelRewardChoice ChoiceFor(LevelRewards reward) => reward switch
    {
        LevelRewards.ElementalAffinity or LevelRewards.ElementalKnowledge => LevelRewardChoice.Element,
        LevelRewards.PhysicalResistance => LevelRewardChoice.PhysicalType,
        _ => LevelRewardChoice.None,
    };



    // Every level up gives at least a skill point; levels past the table give just that.
    private static readonly List<LevelRewards> DefaultLevelRewards = new() { LevelRewards.SkillPoint };

    /// <summary>The rewards for reaching the level. Never null.</summary>
    public static List<LevelRewards> GetLevelRewards(int level)
    {
        return LevelRewardsDict.TryGetValue(level, out List<LevelRewards> rewards) ? rewards : DefaultLevelRewards;
    }

    public static List<string> GetLevelRewardString(int level)
    {
        List<string> stringDescriptions = new();
        List<LevelRewards> rewards = GetLevelRewards(level);
        if (rewards != null)
        {
            foreach (LevelRewards reward in rewards)
            {
                if (RewardsDescriptionDict.TryGetValue(reward, out string description))
                    stringDescriptions.Add(description);
                else Debug.LogWarning($"The reward {reward} was not found in the Reward description dict in the Level up handler.");
            }
            return stringDescriptions;
        }
        else
        {
            Debug.LogWarning($"The rewards list was null when returned by the GetlevelRewards function in the Level up handler.");
            return stringDescriptions;
        }
    }
}

