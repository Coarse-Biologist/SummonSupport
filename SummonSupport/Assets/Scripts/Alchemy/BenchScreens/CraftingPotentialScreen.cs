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
    /// <summary>How much crafting potential one press of a potential's button adds.</summary>
    private const int PotentialStep = 10;

    protected readonly Dictionary<CraftingPotential, int> selectedPotential = new()
    {
        { CraftingPotential.OrganMass, 0 },
        { CraftingPotential.CorePower, 0 },
        { CraftingPotential.EtherDensity, 0 },
    };
    protected Element selectedElement = Element.None;

    protected CraftingPotentialScreen(AlchemyBenchUI bench) : base(bench) { }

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
            Bench.AddElementToggles(needsKnowledge: true, element => selectedElement = element);
        });
    }

    private void AddPotential(Button button, CraftingPotential potential)
    {
        int available = AlchemyInventory.Local.GetCraftingPotential(potential);
        if (selectedPotential[potential] + PotentialStep > available) return;
        selectedPotential[potential] += PotentialStep;
        button.text = $"{GeneralFunctions.GetCleanEnumString(potential)} : {selectedPotential[potential]} / {available} ";

        string text = "Currently selected crafting potential:";
        foreach (KeyValuePair<CraftingPotential, int> selected in selectedPotential)
            text += $"\n{GeneralFunctions.GetCleanEnumString(selected.Key)} : {selected.Value}";
        Bench.SetInstructionsText(text);
    }
}
