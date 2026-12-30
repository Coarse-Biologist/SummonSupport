using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>
/// A bench menu: entries in the center panel, which stay there while the screen an entry opened uses the other
/// panels. Opening another entry replaces that screen.
/// </summary>
public class BenchMenu : BenchScreen
{
    private const string ApartClass = "bench-row--apart";

    private readonly string instructions;
    private readonly List<(string label, Action onClick, Func<bool> when, string look)> apart = new();
    private readonly List<(string label, Action onClick)> entries = new();

    public BenchMenu(AlchemyBenchUI bench, string instructions) : base(bench) => this.instructions = instructions;

    /// <summary>An entry that opens a screen, or another menu, from this menu.</summary>
    public BenchMenu Opens(string label, Func<BenchScreen> screen)
    {
        entries.Add((label, () => Bench.OpenFrom(this, screen())));
        return this;
    }

    public BenchMenu Does(string label, Action action)
    {
        entries.Add((label, action));
        return this;
    }

    /// <summary>
    /// An entry set apart in a row below the menu's own, next to others set apart, for what is only there at times: whenever the
    /// menu is drawn and <paramref name="when"/> holds. <paramref name="look"/>: its style class (CraftingMenu.uss).
    /// </summary>
    public BenchMenu DoesApart(string label, Action action, Func<bool> when, string look)
    {
        apart.Add((label, action, when, look));
        return this;
    }

    /// <summary>As <see cref="DoesApart"/>, for an entry that opens a screen.</summary>
    public BenchMenu OpensApart(string label, Func<BenchScreen> screen, Func<bool> when, string look) =>
        DoesApart(label, () => Bench.OpenFrom(this, screen()), when, look);

    /// <summary>A last entry that closes this menu, back to the one it was opened from.</summary>
    public BenchMenu WithBack() => Does("Back", () => Bench.Close(this));

    public override void Show()
    {
        Bench.SetInstructionsText(instructions);
        foreach ((string label, Action onClick) in entries) Bench.CreateButton(label, Bench.CenterPanel, onClick);
        VisualElement row = null;
        foreach ((string label, Action onClick, Func<bool> when, string look) in apart)
        {
            if (!when()) continue;
            if (row == null)
            {
                row = Bench.CreateButtonRow(Bench.CenterPanel);
                row.AddToClassList(ApartClass);
            }
            Bench.CreateButton(label, row, onClick).AddToClassList(look);
        }
    }
}
