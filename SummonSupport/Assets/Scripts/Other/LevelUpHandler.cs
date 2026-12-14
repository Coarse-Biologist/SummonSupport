using System.Collections.Generic;
using UnityEngine;

public static class LevelUpHandler
{

    /// <summary>Times the player's level: the most Core Power an ability the bench offers may cost (balance settings).</summary>
    public static int CraftingPowerScalar => BalanceSettings_SO.Current.BenchCorePerPlayerLevel;
    /// <summary>Affinity one ElementalAffinity reward gives to its element.</summary>
    public const int AffinityPerReward = 10;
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
    {LevelRewards.PhysicalResistance, $"+{PhysicalResistancePerReward} Physical resistance"},
    {LevelRewards.AbilitySlot, "+1 Ability slot"},
    {LevelRewards.TotalControlllableMinions, "+1 controllable Minions"},
    };

    public static Dictionary<LevelRewards, int> RewardsCostDict = new()
    {
    {LevelRewards.MaximumHealth, 1},
    {LevelRewards.MaximumPower, 1},
    {LevelRewards.HealthRegeneration, 1},
    {LevelRewards.PowerRegeneration, 1},
    {LevelRewards.ElementalAffinity, 1},
    {LevelRewards.PhysicalResistance, 1},
    {LevelRewards.TotalControlllableMinions, 10},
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

