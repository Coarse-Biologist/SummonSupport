/// <summary>Learning a new ability for core power (AlchemyHandler.ConcoctAbility).</summary>
public class AbilityConcoctScreen : BenchScreen
{
    private const string Instructions = "Select an ability to learn for which you have sufficient cores.";

    private Ability selectedAbility;

    public AbilityConcoctScreen(AlchemyBenchUI bench) : base(bench) { }

    private static int CorePower => AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);

    public override void Show()
    {
        Bench.SetInstructionsText(Instructions);
        foreach (Ability ability in GameCatalog.Current.HealingAbilities) AddAbilityButton(ability);
        PlayerStats player = PlayerStats.Instance;
        foreach (Ability ability in GameCatalog.Current.ElementalAbilitiesBelowLevel(player, player.Progression.CurrentLevel, AlchemyInventory.Local.GetHighKnowledges()))
            AddAbilityButton(ability);

        Bench.CreateButton("Confirm", Bench.ActionsPanel, () =>
        {
            if (selectedAbility != null) Bench.SetInstructionsText(AlchemyHandler.ConcoctAbility(selectedAbility));
        });
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            selectedAbility = null;
            Bench.SetInstructionsText(Instructions);
        });
    }

    private void AddAbilityButton(Ability ability)
    {
        Bench.CreateButton(ability.Name, Bench.ListPanel, () =>
        {
            selectedAbility = ability;
            Bench.SetInstructionsText($"{ability.DisplayAbilityInfo()} \n Confirm to concoct {ability.Name} for {Ability.GetCoreCraftingCost(ability)} core power.");
            Bench.SetInstructionsText($"You have {CorePower} core power.", true);
        });
    }
}
