/// <summary>Putting more crafting potential and an element into one of the player's minions (AlchemyHandler.HandleUpgradeResults).</summary>
public class MinionUpgradeScreen : CraftingPotentialScreen
{
    private MinionStats minionToUpgrade;

    public MinionUpgradeScreen(AlchemyBenchUI bench) : base(bench) { }

    protected override string Making => $"Upgrading {AlchemyHandler.LabelOf(minionToUpgrade)}";

    public override void Show()
    {
        ClearSelection();
        minionToUpgrade = null;
        if (AlchemyHandler.Instance.activeMinions.Count == 0)
        {
            Bench.SetInstructionsText("You have no minions to upgrade. Craft one first.");
            return;
        }
        Bench.SetInstructionsText("Which minion would you like to upgrade?");
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
            Bench.CreateButton($"Upgrade {AlchemyHandler.LabelOf(minion)}", Bench.ListPanel, () => SelectMinion(minion));
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Upgrade);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, Bench.Redraw);
    }

    private void SelectMinion(MinionStats minion)
    {
        minionToUpgrade = minion;
        Bench.SetInstructionsText($"Select ingredients and element with which to upgrade {AlchemyHandler.LabelOf(minion)}.");
        ShowPotentialAndElementChoices();
    }

    private void Upgrade()
    {
        if (minionToUpgrade == null)
        {
            Bench.ShowResult(false, "Nothing upgraded. Select a minion first.");
            return;
        }
        bool upgraded = AlchemyHandler.Instance.HandleUpgradeResults(minionToUpgrade, selectedPotential, selectedElement, out string result);
        if (upgraded) Bench.Redraw();
        Bench.ShowResult(upgraded, result);
    }
}
