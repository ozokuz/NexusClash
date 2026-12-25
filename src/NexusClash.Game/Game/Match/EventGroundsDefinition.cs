using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored choice of places on the Map that every Side can race to. <see cref="EventGroundsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EventGroundsDefinition : Resource
{
    /// <summary>How many places are looked for. A Map may have fewer.</summary>
    [Export] public int Count { get; set; }

    /// <summary>How many Build grid cells each covers along x and along z.</summary>
    [Export] public int Cells { get; set; }

    /// <summary>How many cells of open, level ground lie free all round it.</summary>
    [Export] public int ClearCells { get; set; }

    /// <summary>By how much one Team's way there may be shorter than another's, in thousandths of the longer one.</summary>
    [Export] public int UnfairPerMille { get; set; }

    /// <summary>What <see cref="UnfairPerMille"/> may rise to on a Map with fewer than <see cref="LeastCount"/> fair places.</summary>
    [Export] public int MostUnfairPerMille { get; set; }

    /// <summary>With how many places a Map has enough.</summary>
    [Export] public int LeastCount { get; set; }

    /// <summary>The least distance from the middle of one to the middle of another, in metres.</summary>
    [Export] public int LeastSpacing { get; set; }

    public EventGroundsRecord ToRecord() => new()
    {
        Count = Count,
        Cells = Cells,
        ClearCells = ClearCells,
        UnfairPerMille = UnfairPerMille,
        MostUnfairPerMille = MostUnfairPerMille,
        LeastCount = LeastCount,
        LeastSpacing = LeastSpacing,
    };
}
