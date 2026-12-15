using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Spending skill points on the player's upgrades (PlayerProgression.TryBuyUpgrades).</summary>
public class PlayerUpgradeScreen : BenchScreen
{
    private readonly Dictionary<LevelRewards, int> selectedUpgrades = LevelUpHandler.RewardsCostDict.Keys.ToDictionary(reward => reward, _ => 0);
    private int selectedUpgradeCost = 0;
    private Element selectedElement = Element.None;
    private PhysicalType selectedPhysicalType = PhysicalType.None;
    private bool elementTogglesShown;
    private bool physicalTypeTogglesShown;

    public PlayerUpgradeScreen(AlchemyBenchUI bench) : base(bench) { }

    private static PlayerProgression Progression => PlayerStats.Instance.Progression;

    public override void Show()
    {
        Bench.SetInstructionsText($"Use skill-points to purchase upgrades. \nYou have {Progression.SkillPoints} skill-points.");
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Confirm);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, ClearSelection);

        elementTogglesShown = false;
        physicalTypeTogglesShown = false;
        foreach (LevelRewards reward in LevelUpHandler.RewardsCostDict.Keys)
        {
            Bench.CreateButton(LevelUpHandler.RewardsDescriptionDict[reward], Bench.ListPanel, () =>
            {
                // The player may raise any element's affinity, known or not; crafting needs knowledge of the element.
                if (reward == LevelRewards.ElementalAffinity) ShowElementToggles();
                else if (reward == LevelRewards.PhysicalResistance) ShowPhysicalTypeToggles();
                AddUpgrade(reward);
                ShowSelection();
            });
        }
    }

    private void ShowElementToggles()
    {
        if (elementTogglesShown) return;
        elementTogglesShown = true;
        Bench.AddElementToggles(needsKnowledge: false, element =>
        {
            selectedElement = element;
            ShowSelection();
        });
    }

    private void ShowPhysicalTypeToggles()
    {
        if (physicalTypeTogglesShown) return;
        physicalTypeTogglesShown = true;
        Bench.AddChoiceToggles(Enum.GetValues(typeof(PhysicalType)).Cast<PhysicalType>().Where(physical => physical != PhysicalType.None), physical =>
        {
            selectedPhysicalType = physical;
            ShowSelection();
        });
    }

    private void AddUpgrade(LevelRewards reward)
    {
        int price = LevelUpHandler.RewardsCostDict[reward];
        if (selectedUpgradeCost + price > Progression.SkillPoints) return;
        selectedUpgradeCost += price;
        selectedUpgrades[reward] += 1;
    }

    private void Confirm()
    {
        string missingChoice = PlayerProgression.MissingChoice(selectedUpgrades, selectedElement, selectedPhysicalType);
        if (missingChoice != null)
        {
            Bench.SetInstructionsText(missingChoice);
            return;
        }
        Bench.SetInstructionsText(Progression.TryBuyUpgrades(selectedUpgrades, selectedElement, selectedPhysicalType)
            ? $"Upgrade successful! \nYou have {Progression.SkillPoints} skill-points."
            : $"Those upgrades cost {PlayerProgression.UpgradeCost(selectedUpgrades)} skill-points. You have {Progression.SkillPoints}.");
        ClearSelection();
    }

    private void ClearSelection()
    {
        selectedUpgradeCost = 0;
        foreach (LevelRewards reward in selectedUpgrades.Keys.ToList()) selectedUpgrades[reward] = 0;
    }

    private void ShowSelection()
    {
        string text = $"Select upgrades. Remaining Skill-Points: {Progression.SkillPoints - selectedUpgradeCost}. Currently selected upgrades:";
        foreach (KeyValuePair<LevelRewards, int> upgrade in selectedUpgrades)
        {
            if (upgrade.Value == 0) continue;
            text += $"\n{LevelUpHandler.RewardsDescriptionDict[upgrade.Key]} x {upgrade.Value}";
            if (upgrade.Key == LevelRewards.ElementalAffinity) text += selectedElement != Element.None ? $" ({selectedElement})" : " (choose an element)";
            if (upgrade.Key == LevelRewards.PhysicalResistance) text += selectedPhysicalType != PhysicalType.None ? $" ({selectedPhysicalType})" : " (choose a physical type)";
        }
        Bench.SetInstructionsText(text);
    }
}
