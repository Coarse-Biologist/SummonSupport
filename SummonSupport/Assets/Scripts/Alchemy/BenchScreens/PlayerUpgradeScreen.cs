using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Spending skill points on the player's upgrades (PlayerProgression.TryBuyUpgrades).</summary>
public class PlayerUpgradeScreen : BenchScreen
{
    private readonly Dictionary<LevelRewards, int> selectedUpgrades = LevelUpHandler.PurchasableUpgrades.ToDictionary(reward => reward, _ => 0);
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
        foreach (LevelRewards reward in LevelUpHandler.PurchasableUpgrades)
        {
            int price = LevelUpHandler.UpgradeCost(reward);
            Bench.CreateButton($"{LevelUpHandler.RewardsDescriptionDict[reward]} ({price} skill-points)", Bench.ListPanel, () =>
            {
                // The player may raise any element's affinity or knowledge, known or not; crafting needs knowledge of the element.
                ShowChoiceToggles(reward);
                AddUpgrade(reward);
                ShowSelection();
            });
        }
    }

    private void ShowChoiceToggles(LevelRewards reward)
    {
        switch (LevelUpHandler.ChoiceFor(reward))
        {
            case LevelRewardChoice.Element:
                ShowElementToggles();
                break;
            case LevelRewardChoice.PhysicalType:
                ShowPhysicalTypeToggles();
                break;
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
        int price = LevelUpHandler.UpgradeCost(reward);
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
            switch (LevelUpHandler.ChoiceFor(upgrade.Key))
            {
                case LevelRewardChoice.Element:
                    text += selectedElement != Element.None ? $" ({selectedElement})" : " (choose an element)";
                    break;
                case LevelRewardChoice.PhysicalType:
                    text += selectedPhysicalType != PhysicalType.None ? $" ({selectedPhysicalType})" : " (choose a physical type)";
                    break;
            }
        }
        Bench.SetInstructionsText(text);
    }
}
