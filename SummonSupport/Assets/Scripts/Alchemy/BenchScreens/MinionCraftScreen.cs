using System.Collections.Generic;

/// <summary>Crafting a new minion from crafting potential and an element (AlchemyHandler.HandleCraftingResults).</summary>
public class MinionCraftScreen : CraftingPotentialScreen
{
    public MinionCraftScreen(AlchemyBenchUI bench) : base(bench) { }

    public override void Show()
    {
        if (!AlchemyHandler.Instance.HasRoomForMinion)
        {
            Bench.SetInstructionsText(AlchemyHandler.NoMinionRoomMessage);
            return;
        }
        ShowCraftingInfo();
        ShowPotentialAndElementChoices();
        Bench.CreateButton("Confirm", Bench.ActionsPanel, Craft);
        Bench.CreateButton("Clear Selection", Bench.ActionsPanel, () =>
        {
            ClearSelection();
            Bench.Redraw();
        });
    }

    private void Craft()
    {
        string results = AlchemyHandler.Instance.HandleCraftingResults(selectedPotential, selectedElement, Bench.MinionSpawnPosition);
        ClearSelection();
        Bench.Redraw();
        Bench.SetInstructionsText(results);
    }

    private void ShowCraftingInfo()
    {
        Bench.SetInstructionsText("Organs contribute to health, Core Power to mana and ability slots, and Ether to their elemental strength.");
        Bench.SetInstructionsText("\nYou must at least use cores and organs in order to craft a minion.", true);

        string craftingInfo = "";
        bool someIngredientsPresent = false;
        foreach (KeyValuePair<CraftingPotential, int> selected in selectedPotential)
        {
            if (selected.Value <= 0) continue;
            craftingInfo += $"{GeneralFunctions.GetCleanEnumString(selected.Key)}: {selected.Value}. ";
            someIngredientsPresent = true;
        }
        if (someIngredientsPresent) craftingInfo += "\nSelected Ingredients: ";
        Bench.SetInstructionsText(craftingInfo, true);
    }
}
