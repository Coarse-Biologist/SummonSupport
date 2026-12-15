using UnityEngine;

/// <summary>Buying a mod for one of the player's or their minions' abilities (AbilityModHandler.BuyMod).</summary>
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
            Modify();
            ShowModOptions();
        });
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            selectedAbility = null;
            selectedModType = AbilityModTypes.None;
            selectedStatusEffect = null;
            Bench.Redraw();
        });

        // A combined ability is modded through its parts.
        foreach (Ability ability in Bench.PlayerAbilityHandler.Abilities)
            if (ability is not CombinedAbility) AddAbilityButton(ability);
        foreach (LivingBeing minion in Bench.AlchemyHandler.activeMinions)
            if (minion.TryGetComponent(out CreatureAbilityHandler creatureAbilityHandler))
                foreach (Ability ability in creatureAbilityHandler.Abilities)
                    if (ability is not CombinedAbility) AddAbilityButton(ability);
    }

    private void AddAbilityButton(Ability ability)
    {
        Bench.CreateButton(ability.Name, Bench.ListPanel, () =>
        {
            selectedAbility = ability;
            ShowModOptions();
        });
    }

    /// <summary>The selected ability's attributes that can be improved, in place of the list of abilities.</summary>
    private void ShowModOptions()
    {
        if (selectedAbility == null || ModHandler == null) return;
        Bench.ListPanel.Clear();
        Bench.SetInstructionsText(selectedModType != AbilityModTypes.None
            ? $"Confirm to add a mod ({GeneralFunctions.GetCleanEnumString(selectedModType)}) {selectedAbility.Name}"
            : "Select an attribute for the ability which you would like to upgrade.");

        foreach (AbilityModTypes modType in ModHandler.GetModableAttributes(selectedAbility))
        {
            Bench.CreateButton(GeneralFunctions.GetCleanEnumString(modType), Bench.ListPanel, () =>
            {
                SelectModType(modType);
                Bench.SetInstructionsText($"Would you like to improve the {selectedModType} to {selectedAbility.Name}?");
            });
        }
        Bench.CreateButton(GeneralFunctions.GetCleanEnumString(AbilityModTypes.StatusEffect), Bench.ListPanel, ShowStatusEffectOption);
    }

    private void ShowStatusEffectOption()
    {
        Bench.ListPanel.Clear();
        StatusEffectType statusEffect = GameCatalog.StatusEffectTypeFor(selectedAbility);
        if (statusEffect == StatusEffectType.None)
        {
            Bench.SetInstructionsText($"{selectedAbility.Name} has no element, so it has no status effect to add.");
            return;
        }
        Bench.CreateButton(GeneralFunctions.GetCleanEnumString(statusEffect), Bench.ListPanel, () => SelectModType(AbilityModTypes.StatusEffect, statusEffect));
    }

    private void SelectModType(AbilityModTypes modType, StatusEffectType status = StatusEffectType.None)
    {
        selectedStatusEffect = null;
        selectedModType = modType;
        if (status == StatusEffectType.None) return;

        selectedStatusEffect = GameCatalog.StatusEffectOfType(status);
        if (selectedStatusEffect == null) return;
        Bench.SetInstructionsText($"The {GeneralFunctions.GetCleanEnumString(modType)} of {selectedAbility.Name} can be improved for {AbilityModHandler.GetModCost(modType)} core power. You currently have {AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)}");
    }

    private void Modify()
    {
        if (selectedAbility == null || ModHandler == null) return;
        if (selectedModType == AbilityModTypes.None && selectedStatusEffect == null) return;
        Bench.SetInstructionsText(ModHandler.BuyMod(selectedAbility, selectedModType, selectedStatusEffect));
    }
}
