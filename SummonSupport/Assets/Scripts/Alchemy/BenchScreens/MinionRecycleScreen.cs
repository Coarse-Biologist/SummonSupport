using UnityEngine.UIElements;

/// <summary>Recycling one of the player's minions for crafting potential (AlchemyHandler.HandleMinionRecycling).</summary>
public class MinionRecycleScreen : BenchScreen
{
    private MinionStats minionToRecycle;

    public MinionRecycleScreen(AlchemyBenchUI bench) : base(bench) { }

    public override void Show()
    {
        minionToRecycle = null;
        if (AlchemyHandler.Instance.activeMinions.Count == 0)
        {
            Bench.SetInstructionsText("You have no minions to recycle.");
            return;
        }
        Bench.SetInstructionsText("Which minion would you like to recycle for components?");
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Recycle);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, Bench.Redraw);
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions)
        {
            Button button = Bench.CreateButton($"Recycle {AlchemyHandler.LabelOf(minion)}", Bench.ListPanel);
            button.clicked += () => Select(minion, button);
        }
    }

    private void Select(MinionStats minion, Button button)
    {
        minionToRecycle = minion;
        AlchemyBenchUI.HighlightOnly(button);
        Bench.SetInstructionsText($"Recycle {AlchemyHandler.LabelOf(minion)}? You get back {AlchemyHandler.PotentialText(AlchemyHandler.RecycleReturn(minion))}. This is permanent.");
    }

    private void Recycle()
    {
        if (minionToRecycle == null)
        {
            Bench.ShowResult(false, "Nothing recycled. Select a minion first.");
            return;
        }
        string result = AlchemyHandler.Instance.HandleMinionRecycling(minionToRecycle);
        Bench.Redraw();
        Bench.ShowResult(true, result);
    }
}
