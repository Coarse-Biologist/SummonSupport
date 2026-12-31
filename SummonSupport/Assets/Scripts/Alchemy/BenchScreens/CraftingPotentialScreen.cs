using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

/// <summary>
/// A screen that puts crafting potential and an element into a minion: crafting a new one (MinionCraftScreen) or
/// upgrading one (MinionUpgradeScreen).
/// </summary>
public abstract class CraftingPotentialScreen : BenchScreen
{
    protected readonly Dictionary<CraftingPotential, int> selectedPotential = new()
    {
        { CraftingPotential.OrganMass, 0 },
        { CraftingPotential.CorePower, 0 },
        { CraftingPotential.EtherDensity, 0 },
    };
    protected Element selectedElement = Element.None;

    protected CraftingPotentialScreen(AlchemyBenchUI bench) : base(bench) { }

    /// <summary>What the chosen potential is for, as the start of a sentence, e.g. "Crafting".</summary>
    protected abstract string Making { get; }

    protected void ClearSelection()
    {
        selectedElement = Element.None;
        foreach (CraftingPotential potential in selectedPotential.Keys.ToList()) selectedPotential[potential] = 0;
    }

    /// <summary>A button per crafting potential the player has, and the elements they know enough about, in the list panel.</summary>
    protected void ShowPotentialAndElementChoices()
    {
        if (AlchemyInventory.Local == null) throw new Exception("There is no local player's alchemy inventory to craft with.");

        Bench.RebuildList(() =>
        {
            foreach (SS_Structs.CraftingPotentialDict entry in AlchemyInventory.Local.CraftingPotentials)
            {
                CraftingPotential potential = entry.craftingPotential;
                Button button = Bench.CreateButton($"{GeneralFunctions.GetCleanEnumString(potential)} : {entry.value}", Bench.ListPanel);
                button.clicked += () => AddPotential(button, potential);
            }
            Bench.AddElementToggles(needsKnowledge: true, element =>
            {
                selectedElement = element;
                ShowSelection();
            });
        });
    }

    private void AddPotential(Button button, CraftingPotential potential)
    {
        int available = AlchemyInventory.Local.GetCraftingPotential(potential);
        string potentialName = GeneralFunctions.GetCleanEnumString(potential);
        if (AlchemyHandler.PriceOf(selectedPotential[potential] + AlchemyHandler.PotentialStep, FormulaHooks.CraftPriceShare(CraftKind.Minion)) > available)
        {
            Bench.ShowResult(false, $"No more {potentialName.ToLower()} to add. You have {available}, and it is added {AlchemyHandler.PotentialStep} at a time.");
            return;
        }
        selectedPotential[potential] += AlchemyHandler.PotentialStep;
        button.text = $"{potentialName} : {selectedPotential[potential]} / {available} ";
        ShowSelection();
    }

    private void ShowSelection()
    {
        string element = selectedElement != Element.None ? selectedElement.ToString() : "none";
        string text = $"{Making} with {AlchemyHandler.PotentialText(selectedPotential)}. Element: {element}.";
        float priceShare = FormulaHooks.CraftPriceShare(CraftKind.Minion);
        if (priceShare != 1f) text += $"\nThis craft costs {100f * System.Math.Abs(1f - priceShare):0}% {(priceShare < 1f ? "less" : "more")}.";
        Bench.SetInstructionsText(text);
    }
}
