/// <summary>
/// One screen of the alchemy bench. It keeps its own choices for as long as it is open, and draws itself into the
/// bench's panels from them; the bench opens it, returns to it and draws it again (AlchemyBenchUI.Redraw).
/// </summary>
public abstract class BenchScreen
{
    protected readonly AlchemyBenchUI Bench;

    protected BenchScreen(AlchemyBenchUI bench) => Bench = bench;

    /// <summary>Draws the screen into the bench's panels, which the bench has just cleared.</summary>
    public abstract void Show();
}
