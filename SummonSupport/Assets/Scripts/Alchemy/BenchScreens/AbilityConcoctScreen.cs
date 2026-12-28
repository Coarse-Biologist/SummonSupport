using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>Learning a new ability for core power (AlchemyHandler.ConcoctAbility).</summary>
public class AbilityConcoctScreen : BenchScreen
{
    private Ability selectedAbility;

    public AbilityConcoctScreen(AlchemyBenchUI bench) : base(bench) { }

    private static int CorePower => AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);

    public override void Show()
    {
        selectedAbility = null;
        PlayerStats player = PlayerStats.Instance;
        List<Ability> known = player.abilityHandler.Abilities;
        HashSet<Ability> offered = new();
        foreach (Ability ability in GameCatalog.Current.HealingAbilities)
            if (!known.Contains(ability)) offered.Add(ability);
        offered.UnionWith(GameCatalog.Current.ElementalAbilitiesBelowLevel(player, player.Progression.CurrentLevel, AlchemyInventory.Local.GetHighKnowledges()));

        // What the player's level or knowledge still keeps from them.
        HashSet<Ability> hidden = new();
        foreach (GameCatalog.ElementCategories category in GameCatalog.Current.ElementalEntries)
            foreach (Ability ability in category.Abilities)
                if (ability != null && !known.Contains(ability) && !offered.Contains(ability)) hidden.Add(ability);

        if (offered.Count == 0)
        {
            Bench.SetInstructionsText(hidden.Count > 0
                ? "There is nothing new to learn yet. Raise your level or elemental knowledge."
                : "You already know every ability there is to learn here.");
            return;
        }

        string instructions = $"Select an ability to learn. You have {CorePower} core power.";
        if (hidden.Count > 0) instructions += $"\n{hidden.Count} more need{(hidden.Count == 1 ? "s" : "")} a higher level or more elemental knowledge.";
        Bench.SetInstructionsText(instructions);
        foreach (Ability ability in offered) AddAbilityButton(ability);
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Confirm);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, Bench.Redraw);
    }

    private void AddAbilityButton(Ability ability)
    {
        Button button = Bench.CreateButton(ability.Name, Bench.ListPanel);
        button.clicked += () =>
        {
            selectedAbility = ability;
            AlchemyBenchUI.HighlightOnly(button);
            Bench.SetInstructionsText($"{ability.DisplayAbilityInfo()}\nConfirm to learn {ability.Name} for {Ability.GetCoreCraftingCost(ability)} core power. You have {CorePower}.");
        };
    }

    private void Confirm()
    {
        if (selectedAbility == null)
        {
            Bench.ShowResult(false, "Nothing learned. Select an ability first.");
            return;
        }
        bool learned = AlchemyHandler.ConcoctAbility(selectedAbility, out string result);
        if (learned) Bench.Redraw();
        Bench.ShowResult(learned, result);
    }
}
