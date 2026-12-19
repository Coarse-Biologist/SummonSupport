/// <summary>Recycling one of the player's minions for crafting potential (AlchemyHandler.HandleMinionRecycling).</summary>
public class MinionRecycleScreen : BenchScreen
{
    private MinionStats minionToRecycle;

    public MinionRecycleScreen(AlchemyBenchUI bench) : base(bench) { }

    public override void Show()
    {
        Bench.SetInstructionsText("Which Minion would you like to recycle for components?");
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Recycle);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () => minionToRecycle = null);
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
            Bench.CreateButton($"Recycle {minion.Name}", Bench.ListPanel, () => minionToRecycle = minion);
    }

    private void Recycle()
    {
        if (minionToRecycle == null)
        {
            Bench.SetInstructionsText("Select the minion to recycle first.");
            return;
        }
        AlchemyHandler.HandleMinionRecycling(minionToRecycle);
        minionToRecycle = null;
        Bench.Redraw();
    }
}
