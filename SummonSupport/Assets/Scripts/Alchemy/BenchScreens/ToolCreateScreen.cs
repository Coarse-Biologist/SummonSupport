using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>
/// Making the alchemy tools the party has had the idea for (PartyLessons.ToolsToMake). It costs nothing, and one player
/// making a tool makes it for everyone. The host makes it, so a client hears of it a moment later.
/// </summary>
public class ToolCreateScreen : BenchScreen
{
    private AlchemyTool? selected;
    private AlchemyTool? creating; // asked for, and not made yet

    public ToolCreateScreen(AlchemyBenchUI bench) : base(bench) { }

    private static string NameOf(AlchemyTool tool) => GeneralFunctions.GetCleanEnumString(tool);
    private static string Bonus => $"{BalanceSettings_SO.Current.ToolBonusPerTool * 100f:0.#}%";

    public override void Show()
    {
        List<AlchemyTool> tools = PartyLessons.ToolsToMake();
        if (selected is AlchemyTool gone && !tools.Contains(gone)) selected = null; // another player made it

        foreach (AlchemyTool tool in tools)
        {
            Button button = Bench.CreateButton(NameOf(tool), Bench.ListPanel);
            AlchemyBenchUI.SetButtonHighlighted(button, tool == selected);
            button.clicked += () =>
            {
                selected = tool;
                Bench.Redraw();
            };
        }
        if (tools.Count > 0) Bench.CreateButton("Create", Bench.ActionsPanel, Create);

        Bench.SetInstructionsText(
            selected is AlchemyTool chosen ? $"{NameOf(chosen)}\nCreate it for your whole party, free of charge? Every tool makes everyone's crafting {Bonus} more efficient."
            : tools.Count > 0 ? "Which of your ideas do you want to turn into a tool?"
            : "You have no ideas for new tools. Research notes in the elemental rooms and the boss arenas may inspire you.");
        if (creating is AlchemyTool made && PartyLessons.HasMade(made))
        {
            creating = null;
            Bench.ShowResult(true, $"{NameOf(made)} created! Everyone in your party now crafts {Bonus} more efficiently.");
        }
    }

    private void Create()
    {
        if (selected is not AlchemyTool tool)
        {
            Bench.ShowResult(false, "Nothing created. Select a tool first.");
            return;
        }
        creating = tool;
        PartyLessons.Instance.MakeTool(tool); // the bench draws this screen again once it is made
    }
}
