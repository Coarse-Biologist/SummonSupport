using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Buying a mod for one of the player's or their minions' abilities: an attribute (AbilityModHandler.BuyMod), or a
/// status effect of a category the ability takes (AbilityModHandler.BuyStatusEffect), each category bought on its own.
/// </summary>
public class AbilityModScreen : BenchScreen
{
    private Ability selectedAbility;
    private AbilityModTypes selectedModType = AbilityModTypes.None;
    private StatusEffects selectedStatusEffect;

    public AbilityModScreen(AlchemyBenchUI bench) : base(bench) { }

    private static AbilityModHandler ModHandler => AbilityModHandler.Instance;

    public override void Show()
    {
        if (ModHandler == null) Debug.Log("No modhandler found");
        Bench.SetInstructionsText("Select the ability you would like to modify.");
        Bench.CreateButton("Confirm", Bench.ActionsPanel, () =>
        {
            ShowModOptions();
            Modify(); // after, so the bench says what was bought
        });
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            selectedAbility = null;
            selectedModType = AbilityModTypes.None;
            selectedStatusEffect = null;
            Bench.Redraw();
        });

        // A combined ability is modded through its parts.
        AddAbilityButtons("Your abilities", Bench.PlayerAbilityHandler.Abilities);
        foreach (LivingBeing minion in AlchemyHandler.Instance.activeMinions)
            if (minion.TryGetComponent(out CreatureAbilityHandler creatureAbilityHandler))
                AddAbilityButtons($"{AlchemyHandler.LabelOf(minion)}'s abilities", creatureAbilityHandler.Abilities);
    }

    private void AddAbilityButtons(string title, List<Ability> abilities)
    {
        VisualElement row = Bench.CreateButtonRow(Bench.ListPanel, title);
        foreach (Ability ability in abilities)
        {
            if (ability is CombinedAbility) continue;
            Bench.CreateButton(ability.Name, row, () =>
            {
                selectedAbility = ability;
                ShowModOptions();
            });
        }
    }

    /// <summary>The selected ability's attributes that can be improved, and the categories of status effect it can take, in place of the list of abilities.</summary>
    private void ShowModOptions()
    {
        if (selectedAbility == null || ModHandler == null) return;
        Bench.SetInstructionsText(selectedModType != AbilityModTypes.None
            ? $"Confirm to add a mod ({GeneralFunctions.GetCleanEnumString(selectedModType)}) {selectedAbility.Name}"
            : "Select an attribute for the ability which you would like to upgrade.");

        Bench.RebuildList(() =>
        {
            foreach (AbilityModTypes modType in ModHandler.GetModableAttributes(selectedAbility))
            {
                Button button = Bench.CreateButton(GeneralFunctions.GetCleanEnumString(modType), Bench.ListPanel);
                AlchemyBenchUI.SetButtonHighlighted(button, modType == selectedModType);
                button.clicked += () =>
                {
                    SelectModType(modType);
                    AlchemyBenchUI.HighlightOnly(button);
                    Bench.SetInstructionsText($"The {GeneralFunctions.GetCleanEnumString(modType)} of {selectedAbility.Name} can be improved for {AbilityModHandler.GetModCost(modType)} core power. You currently have {CorePower}.");
                };
            }
            // Each category of status effect the ability takes is bought on its own.
            foreach (StatusEffectCategory category in System.Enum.GetValues(typeof(StatusEffectCategory)))
                if (GameCatalog.Takes(selectedAbility, category))
                    Bench.CreateButton($"Add {GeneralFunctions.GetCleanEnumString(category)}", Bench.ListPanel, () => ShowStatusEffectOptions(category));
        });
    }

    private static int CorePower => AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);

    private void ShowStatusEffectOptions(StatusEffectCategory category)
    {
        string categoryName = GeneralFunctions.GetCleanEnumString(category).ToLower();
        List<StatusEffects> statusEffects = GameCatalog.StatusEffectsFor(selectedAbility, Bench.PlayerAbilityHandler.GetComponent<LivingBeing>(), category);
        if (statusEffects.Count == 0)
        {
            Bench.RebuildList(() => { });
            Bench.SetInstructionsText(selectedAbility.ElementTypes.Count == 0
                ? selectedAbility.AbilityTypeTag == AbilityTypeTag.BuffsTarget
                    ? $"A support ability without an element takes the {categoryName}s of elements you have at least {BalanceSettings_SO.Current.AffinityToSlotElement} affinity in. You have none yet."
                    : $"{selectedAbility.Name} has no element, so it has no {categoryName} to add."
                : $"There is no {categoryName} of {selectedAbility.ElementTypes[0]} yet.");
            return;
        }
        Bench.SetInstructionsText($"Select the {categoryName} to add to {selectedAbility.Name}, for {BalanceSettings_SO.Current.StatusEffectModCost(category)} core power. You currently have {CorePower}.");
        Bench.RebuildList(() =>
        {
            foreach (StatusEffects statusEffect in statusEffects)
            {
                bool owned = ModHandler.HasStatusEffect(selectedAbility, statusEffect);
                Button button = Bench.CreateButton(owned ? $"{statusEffect.Name} (added)" : statusEffect.Name, Bench.ListPanel);
                button.clicked += () =>
                {
                    SelectStatusEffect(statusEffect);
                    AlchemyBenchUI.HighlightOnly(button);
                };
            }
        });
    }

    private void SelectModType(AbilityModTypes modType)
    {
        selectedStatusEffect = null;
        selectedModType = modType;
    }

    private void SelectStatusEffect(StatusEffects statusEffect)
    {
        selectedModType = AbilityModTypes.None;
        selectedStatusEffect = statusEffect;
        Bench.SetInstructionsText($"Confirm to add {statusEffect.Name} to {selectedAbility.Name} for {BalanceSettings_SO.Current.StatusEffectModCost(statusEffect.Category)} core power. You currently have {CorePower}.");
    }

    private void Modify()
    {
        if (ModHandler == null) return;
        if (selectedAbility == null)
        {
            Bench.ShowResult(false, "Nothing modified. Select an ability first.");
            return;
        }
        bool modified = false;
        string result = $"Nothing modified. Select what to add to {selectedAbility.Name} first.";
        if (selectedStatusEffect != null) modified = ModHandler.BuyStatusEffect(selectedAbility, selectedStatusEffect, out result);
        else if (selectedModType != AbilityModTypes.None) modified = ModHandler.BuyMod(selectedAbility, selectedModType, out result);
        Bench.ShowResult(modified, result);
    }
}
