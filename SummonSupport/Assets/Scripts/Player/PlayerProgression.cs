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
    [field: SerializeField] public int SkillPoints { private set; get; } = 1;
    /// <summary>How many of the party's skill point lessons (PartyImprovement.SkillPoints) this player has had their points for.</summary>
    public int SkillPointLessonsReceived { private set; get; }
    /// <summary>The element the player chose when they made their character, whose special ability they learn at FirstSpecialLevel. None in saves from before it was kept.</summary>
    public Element OwnElement { private set; get; }
    private const int FirstSpecialLevel = 2;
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
        FormulaHooks.LevelledUp(CurrentLevel);
        LearnOwnSpecial();
        EventDeclarer.PlayerLevelUp?.Invoke(LevelUpHandler.GetLevelRewardString(CurrentLevel));
    }

    /// <summary>
    /// Local player: teaches them the special ability of their own element once they have reached the level for it, and says so.
    /// Runs at each level up and when the character is loaded, for those who passed that level before there was one.
    /// </summary>
    public void LearnOwnSpecial()
    {
        if (CurrentLevel < FirstSpecialLevel) return;
        // Settled once: what they are best with later must not teach them another.
        if (OwnElement == Element.None) OwnElement = stats.GetHighestAffinity(out _);
        Ability special = GameCatalog.Current.SpecialOf(OwnElement);
        if (!stats.abilityHandler.TryLearnAbility(special) || UI_DocHandler.Instance == null) return;
        UI_DocHandler.Instance.Dialogue?.Say(special, "A special ability", $"You learned {special.Name}, the special ability of {OwnElement}! Place it in a slot at the alchemy bench.");
    }
    public void SetOwnElement(Element element)
    {
        OwnElement = element;
    }
    public void SetLevel(int level)
    {
        CurrentLevel = level;
    }
    public void SetSkillPoints(int value)
    {
        SkillPoints = value;
    }
    public void SetSkillPointLessonsReceived(int count)
    {
        SkillPointLessonsReceived = count;
    }
    /// <summary>
    /// Local player: gives the points of the party's skill point lessons they have not had yet: a new one, or those from
    /// before they joined. Runs when the lessons change and when the character is loaded or made.
    /// </summary>
    public void ReceiveSkillPointLessons()
    {
        int missing = PartyLessons.Count(PartyImprovement.SkillPoints) - SkillPointLessonsReceived;
        if (missing <= 0) return;
        SkillPointLessonsReceived += missing;
        SkillPoints += Mathf.RoundToInt(missing * BalanceSettings_SO.Current.ImprovementAmount(PartyImprovement.SkillPoints));
    }
    /// <summary>The skill points these bench upgrades cost (see LevelUpHandler.UpgradeCost).</summary>
    public static int UpgradeCost(Dictionary<LevelRewards, int> upgrades)
    {
        int cost = 0;
        foreach (KeyValuePair<LevelRewards, int> upgrade in upgrades) cost += LevelUpHandler.UpgradeCost(upgrade.Key) * upgrade.Value;
        return cost;
    }

    /// <summary>What the player still has to choose for these bench upgrades (see LevelUpHandler.ChoiceFor); null if nothing.</summary>
    public static string MissingChoice(Dictionary<LevelRewards, int> upgrades, Element element, PhysicalType physical)
    {
        foreach (KeyValuePair<LevelRewards, int> upgrade in upgrades)
        {
            if (upgrade.Value <= 0) continue;
            switch (LevelUpHandler.ChoiceFor(upgrade.Key))
            {
                case LevelRewardChoice.Element when element == Element.None:
                    return "Nothing bought yet. Choose an element for the elemental upgrades.";
                case LevelRewardChoice.PhysicalType when physical == PhysicalType.None:
                    return "Nothing bought yet. Choose a physical type for the resistance.";
            }
        }
        return null;
    }

    /// <summary>
    /// Buys bench upgrades with skill points. Buys nothing and returns false if none are chosen, they cost more than
    /// the player has, or a choice they need is missing (see MissingChoice).
    /// </summary>
    public bool TryBuyUpgrades(Dictionary<LevelRewards, int> upgrades, Element element, PhysicalType physical)
    {
        int cost = UpgradeCost(upgrades);
        if (cost <= 0 || cost > SkillPoints || MissingChoice(upgrades, element, physical) != null) return false;
        SkillPoints -= cost;
        GainLevelRewards(upgrades, element, physical);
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
    /// The element an affinity or knowledge reward goes to when none was chosen (the automatic level-up reward):
    /// the element the player knows most about, or with no knowledge yet, a random element.
    /// </summary>
    private Element GetDefaultRewardElement()
    {
        Element element = Element.None;
        int bestKnowledge = 0;
        foreach (SS_Structs.ElementKnowledge entry in stats.Alchemy.Knowledge)
        {
            if (entry.value > bestKnowledge && entry.elementType != Element.None)
            {
                bestKnowledge = entry.value;
                element = entry.elementType;
            }
        }
        if (element != Element.None) return element;

        // Any element but None, which comes first.
        Element[] elements = (Element[])Enum.GetValues(typeof(Element));
        return elements[UnityEngine.Random.Range(1, elements.Length)];
    }


    /// <summary>
    /// Grants each reward the given number of times. The one place level-up and bench rewards are applied.
    /// An affinity reward without an element goes to GetAffinityRewardElement; a resistance reward needs a physical type.
    /// </summary>
    public void GainLevelRewards(Dictionary<LevelRewards, int> rewards, Element element, PhysicalType physical = PhysicalType.None)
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
                    stats.ChangeAffinity(element != Element.None ? element : GetDefaultRewardElement(), LevelUpHandler.AffinityPerReward * times);
                    break;
                case LevelRewards.ElementalKnowledge:
                    stats.Alchemy.IncrementElementalKnowledge(element != Element.None ? element : GetDefaultRewardElement(), LevelUpHandler.KnowledgePerReward * times);
                    break;
                case LevelRewards.PhysicalResistance:
                    if (physical == PhysicalType.None) Debug.LogWarning("A physical resistance reward needs a physical type; none was given.");
                    else stats.ChangePhysicalResistance(physical, LevelUpHandler.PhysicalResistancePerReward * times);
                    break;
                default:
                    Debug.LogWarning($"There is no behavior implimented for the level up reward {reward.Key}");
                    break;
            }
        }
    }
}
