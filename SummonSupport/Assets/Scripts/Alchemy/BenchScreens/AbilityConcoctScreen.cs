using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

/// <summary>
/// Learning a new ability for core power (AlchemyHandler.ConcoctAbility). It offers the kinds of ability the party can
/// craft (AlchemyHandler.CanCraft), and says which kinds they still have to find a handwritten note for.
/// </summary>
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

        // What is still kept from the player: kinds the party has not learned to craft, and, of the kinds they have, what
        // needs a higher level or more knowledge.
        SortedSet<AbilityCategory> locked = new();
        int hidden = 0;
        foreach (Ability ability in GameCatalog.Current.CraftableAbilities())
        {
            if (known.Contains(ability)) continue;
            if (!AlchemyHandler.Instance.CanCraft(ability.Category)) locked.Add(ability.Category);
            else if (!offered.Contains(ability)) hidden++;
        }
        offered.RemoveWhere(ability => !AlchemyHandler.Instance.CanCraft(ability.Category));
        string lockedText = locked.Count > 0
            ? $"\nYou cannot craft these kinds of ability yet: {string.Join(", ", locked)}. Handwritten notes in the villages, the elemental rooms and the boss arenas teach them."
            : "";

        if (offered.Count == 0)
        {
            if (hidden == 0 && locked.Count > 0 && !GameCatalog.Current.CraftableAbilities().Any(ability => AlchemyHandler.Instance.CanCraft(ability.Category)))
            {
                Bench.SetInstructionsText($"You cannot craft any kind of ability yet. Look for handwritten notes in the villages, the elemental rooms and the boss arenas: each can teach your party one of these: {string.Join(", ", locked)}.");
                return;
            }
            string nothing = hidden > 0 ? "There is nothing new to learn yet. Raise your level or elemental knowledge."
                : locked.Count > 0 ? "You already know every ability you can craft."
                : "You already know every ability there is to learn here.";
            Bench.SetInstructionsText(nothing + lockedText);
            return;
        }

        string instructions = $"Select an ability to learn. You have {CorePower} core power.";
        if (hidden > 0) instructions += $"\n{hidden} more need{(hidden == 1 ? "s" : "")} a higher level or more elemental knowledge.";
        instructions += lockedText;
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
