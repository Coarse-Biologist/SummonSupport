using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>
/// Learning a new ability for core power (AlchemyHandler.ConcoctAbility). It offers the kinds of ability the party can
/// craft (PartyLessons.CanCraft), and says which kinds they still have to find a handwritten note for. It also offers the
/// special abilities of the elements the player knows enough about, which need neither note nor level.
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
        offered.UnionWith(GameCatalog.Current.AbilitiesBelowLevel(player, player.Progression.CurrentLevel, AlchemyInventory.Local.GetHighKnowledges()));

        // Kinds the party has not learned to craft are not offered, nor named. Of the kinds it has, some may need a higher
        // level or more knowledge.
        bool knowsAKind = false;
        bool moreKinds = false;
        int hidden = 0;
        foreach (Ability ability in GameCatalog.Current.CraftableAbilities())
        {
            if (!PartyLessons.CanCraft(ability.Category))
            {
                moreKinds = true;
                continue;
            }
            knowsAKind = true;
            if (!known.Contains(ability) && !offered.Contains(ability)) hidden++;
        }
        offered.RemoveWhere(ability => !PartyLessons.CanCraft(ability.Category));

        int lockedSpecials = 0;
        foreach (GameCatalog.SpecialEntry special in GameCatalog.Current.SpecialEntries)
        {
            if (special.Ability == null || known.Contains(special.Ability)) continue;
            if (AlchemyHandler.KnowsEnoughForSpecial(special.Element)) offered.Add(special.Ability);
            else lockedSpecials++;
        }
        string specialsHint = lockedSpecials == 0 ? ""
            : $"\n{lockedSpecials} element{(lockedSpecials == 1 ? "" : "s")} will teach you a special ability once you have {BalanceSettings_SO.Current.SpecialAbilityKnowledge} knowledge of {(lockedSpecials == 1 ? "it" : "them")}.";

        if (offered.Count == 0)
        {
            Bench.SetInstructionsText((!knowsAKind ? "You have not learned to craft abilities yet. Look for handwritten notes in the villages, the elemental rooms and the boss arenas."
                : hidden > 0 ? "There is nothing new to learn yet. Raise your level or elemental knowledge."
                : moreKinds ? "You already know every ability you can craft. Handwritten notes can teach you to craft more."
                : "You already know every ability there is to learn here.") + specialsHint);
            return;
        }

        string instructions = $"Select an ability to learn. You have {CorePower} core power.";
        if (hidden > 0) instructions += $"\n{hidden} more need{(hidden == 1 ? "s" : "")} a higher level or more elemental knowledge.";
        Bench.SetInstructionsText(instructions + specialsHint);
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
            Bench.SetInstructionsText($"{ability.DisplayAbilityInfo()}\nConfirm to learn {ability.Name} for {AlchemyHandler.LearnPrice(ability)} core power. You have {CorePower}.");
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
