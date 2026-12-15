using System;
using System.Collections.Generic;

/// <summary>
/// A bench menu: entries in the center panel, which stay there while the screen an entry opened uses the other
/// panels. Opening another entry replaces that screen.
/// </summary>
public class BenchMenu : BenchScreen
{
    private readonly string instructions;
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

    /// <summary>A last entry that closes this menu, back to the one it was opened from.</summary>
    public BenchMenu WithBack() => Does("Back", () => Bench.Close(this));

    public override void Show()
    {
        Bench.SetInstructionsText(instructions);
        foreach ((string label, Action onClick) in entries) Bench.CreateButton(label, Bench.CenterPanel, onClick);
    }
}
