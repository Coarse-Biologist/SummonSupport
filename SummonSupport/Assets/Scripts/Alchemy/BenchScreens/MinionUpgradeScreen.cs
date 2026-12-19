using System.Collections.Generic;

/// <summary>Putting more crafting potential and an element into one of the player's minions (AlchemyHandler.HandleUpgradeResults).</summary>
public class MinionUpgradeScreen : CraftingPotentialScreen
{
    private MinionStats minionToUpgrade;

    public MinionUpgradeScreen(AlchemyBenchUI bench) : base(bench) { }

    public override void Show()
    {
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
            Bench.CreateButton($"Upgrade {minion.Name}", Bench.ListPanel, () => SelectMinion(minion));
        ShowUpgradeInfo();
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Upgrade);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            ClearSelection();
            minionToUpgrade = null;
            Bench.Redraw();
        });
    }

    private void SelectMinion(MinionStats minion)
    {
        minionToUpgrade = minion;
        Bench.SetInstructionsText($"Select ingredients and element with which to upgrade {minion.Name}.");
        ShowPotentialAndElementChoices();
    }

    private void Upgrade()
    {
        if (minionToUpgrade == null) return;
        string results = AlchemyHandler.Instance.HandleUpgradeResults(minionToUpgrade, selectedPotential, selectedElement);
        ClearSelection();
        Bench.Redraw();
        Bench.SetInstructionsText(results);
    }

    private void ShowUpgradeInfo()
    {
        string text = "Which Minion would you like to upgrade?\nAllocated Crafting Potential: ";
        foreach (KeyValuePair<CraftingPotential, int> selected in selectedPotential)
            if (selected.Value > 0) text += $"\n{selected.Key}: {selected.Value}. ";
        Bench.SetInstructionsText(text);
    }
}
