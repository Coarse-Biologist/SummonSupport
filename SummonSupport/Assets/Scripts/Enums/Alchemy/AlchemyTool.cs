using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The alchemy tools, simplest first: the order the party thinks of them in (<see cref="AlchemyToolOrder"/>).
/// Saves and assets store a tool by its number, so a number never changes: a new tool takes the next free one, wherever it is listed.
/// </summary>
public enum AlchemyTool
{
    ImprovedBeakers = 0,
    AccurateWeights = 1,
    Thermometer = 2,
    Barometer = 3,
    Pipette = 4,
    MicroPipette = 5,
    VolumetricFlask = 6,
    MagnifyingGlass = 7,
    ArcSpring = 8,
    Filter = 9,
    Centrifuge = 10,
    Chromatograph = 19,
    LightMicroscope = 11,
    CompoundMicroscope = 12,
    DarkFieldMicroscope = 13,
    PhaseShiftMicroscope = 14,
    TransmissionElectronMicroscope = 15,
    ScanningElectronMicroscope = 16,
    NuclearMagneticResonator = 17,
    MassSpectrometer = 18,
}

/// <summary>The order in which research notes give the party the ideas for the alchemy tools.</summary>
public static class AlchemyToolOrder
{
    // Written out only where it differs from the numbers, which is the order C# itself lists an enum in.
    private static readonly Dictionary<AlchemyTool, AlchemyTool> ThoughtOfJustBefore = new()
    {
        { AlchemyTool.Chromatograph, AlchemyTool.LightMicroscope },
    };

    /// <summary>Every tool, simplest first.</summary>
    public static readonly IReadOnlyList<AlchemyTool> SimplestFirst = ((AlchemyTool[])Enum.GetValues(typeof(AlchemyTool)))
        .OrderBy(tool => ThoughtOfJustBefore.TryGetValue(tool, out AlchemyTool next) ? (int)next - 0.5f : (int)tool)
        .ToArray();
}
