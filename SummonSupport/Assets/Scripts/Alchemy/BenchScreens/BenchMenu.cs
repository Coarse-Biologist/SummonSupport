using System;
using System.Collections.Generic;

/// <summary>
/// A bench menu: entries in the center panel, which stay there while the screen an entry opened uses the other
/// panels. Opening another entry replaces that screen.
/// </summary>
public class BenchMenu : BenchScreen
{
    private const string ApartClass = "bench-button--apart";

    private readonly string instructions;
    private readonly List<(string label, Action onClick, bool apart)> entries = new();

    public BenchMenu(AlchemyBenchUI bench, string instructions) : base(bench) => this.instructions = instructions;

    /// <summary>An entry that opens a screen, or another menu, from this menu.</summary>
    public BenchMenu Opens(string label, Func<BenchScreen> screen)
    {
        entries.Add((label, () => Bench.OpenFrom(this, screen()), false));
        return this;
    }

    public BenchMenu Does(string label, Action action)
    {
        entries.Add((label, action, false));
        return this;
    }

    /// <summary>An entry set apart below the ones before it, for what is not part of the bench's work.</summary>
    public BenchMenu DoesApart(string label, Action action)
    {
        entries.Add((label, action, true));
        return this;
    }

    /// <summary>A last entry that closes this menu, back to the one it was opened from.</summary>
    public BenchMenu WithBack() => Does("Back", () => Bench.Close(this));

    public override void Show()
    {
        Bench.SetInstructionsText(instructions);
        foreach ((string label, Action onClick, bool apart) in entries)
            Bench.CreateButton(label, Bench.CenterPanel, onClick).EnableInClassList(ApartClass, apart);
    }
}
