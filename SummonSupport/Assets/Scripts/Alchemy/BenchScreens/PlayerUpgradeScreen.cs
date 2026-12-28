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
        Bench.SetInstructionsText($"Use skill points to purchase upgrades.\nYou have {SkillPointsText(Progression.SkillPoints)}.");
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Confirm);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            ClearSelection();
            Bench.SetInstructionsText($"Selection cleared. You have {SkillPointsText(Progression.SkillPoints)}.");
        });

        elementTogglesShown = false;
        physicalTypeTogglesShown = false;
        foreach (LevelRewards reward in LevelUpHandler.PurchasableUpgrades)
        {
            int price = LevelUpHandler.UpgradeCost(reward);
            Bench.CreateButton($"{LevelUpHandler.RewardsDescriptionDict[reward]} ({SkillPointsText(price)})", Bench.ListPanel, () =>
            {
                // The player may raise any element's affinity or knowledge, known or not; crafting needs knowledge of the element.
                if (!TryAddUpgrade(reward)) return;
                ShowChoiceToggles(reward);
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

    private bool TryAddUpgrade(LevelRewards reward)
    {
        int price = LevelUpHandler.UpgradeCost(reward);
        int remaining = Progression.SkillPoints - selectedUpgradeCost;
        if (price > remaining)
        {
            Bench.ShowResult(false, $"{UpgradeName(reward)} not added. It costs {SkillPointsText(price)}; you have {remaining} left to spend.");
            return false;
        }
        selectedUpgradeCost += price;
        selectedUpgrades[reward] += 1;
        return true;
    }

    private void Confirm()
    {
        if (selectedUpgradeCost == 0)
        {
            Bench.ShowResult(false, "Nothing bought. Select an upgrade first.");
            return;
        }
        string missingChoice = PlayerProgression.MissingChoice(selectedUpgrades, selectedElement, selectedPhysicalType);
        if (missingChoice != null)
        {
            Bench.ShowResult(false, missingChoice);
            return;
        }
        int cost = selectedUpgradeCost;
        bool bought = Progression.TryBuyUpgrades(selectedUpgrades, selectedElement, selectedPhysicalType);
        Bench.ShowResult(bought, bought
            ? $"Bought: {SelectedUpgradesText()}. Spent {SkillPointsText(cost)}; {Progression.SkillPoints} left."
            : $"Nothing bought. Those upgrades cost {SkillPointsText(cost)}; you have {Progression.SkillPoints}.");
        ClearSelection();
    }

    private static string SkillPointsText(int points) => points == 1 ? "1 skill point" : $"{points} skill points";

    // The rewards' descriptions cheer ("+1% Maximum health!"), which doesn't fit inside a sentence.
    private static string UpgradeName(LevelRewards reward) => LevelUpHandler.RewardsDescriptionDict[reward].TrimEnd('!');

    // E.g. "+1% Maximum health x 2, +10 Elemental affinity (Fire)".
    private string SelectedUpgradesText()
    {
        List<string> upgrades = new();
        foreach (KeyValuePair<LevelRewards, int> upgrade in selectedUpgrades)
        {
            if (upgrade.Value == 0) continue;
            string choice = LevelUpHandler.ChoiceFor(upgrade.Key) switch
            {
                LevelRewardChoice.Element => $" ({selectedElement})",
                LevelRewardChoice.PhysicalType => $" ({selectedPhysicalType})",
                _ => "",
            };
            upgrades.Add(UpgradeName(upgrade.Key) + choice + (upgrade.Value > 1 ? $" x {upgrade.Value}" : ""));
        }
        return string.Join(", ", upgrades);
    }

    private void ClearSelection()
    {
        selectedUpgradeCost = 0;
        foreach (LevelRewards reward in selectedUpgrades.Keys.ToList()) selectedUpgrades[reward] = 0;
    }

    private void ShowSelection()
    {
        string text = $"Select upgrades. Remaining skill points: {Progression.SkillPoints - selectedUpgradeCost}. Currently selected upgrades:";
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
