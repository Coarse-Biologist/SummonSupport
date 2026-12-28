/// <summary>Crafting a new minion from crafting potential and an element (AlchemyHandler.HandleCraftingResults).</summary>
public class MinionCraftScreen : CraftingPotentialScreen
{
    public MinionCraftScreen(AlchemyBenchUI bench) : base(bench) { }

    protected override string Making => "Crafting";

    public override void Show()
    {
        ClearSelection();
        if (!AlchemyHandler.Instance.HasRoomForMinion)
        {
            Bench.ShowResult(false, AlchemyHandler.NoMinionRoomMessage);
            return;
        }
        Bench.SetInstructionsText("Organs contribute to health, Core Power to mana and ability slots, and Ether to their elemental strength.\n" +
                                  "You must at least use cores and organs in order to craft a minion.");
        ShowPotentialAndElementChoices();
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Craft);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, Bench.Redraw);
    }

    private void Craft()
    {
        bool crafted = AlchemyHandler.Instance.HandleCraftingResults(selectedPotential, selectedElement, Bench.MinionSpawnPosition, out string result);
        if (crafted) Bench.Redraw();
        Bench.ShowResult(crafted, result);
    }
}
