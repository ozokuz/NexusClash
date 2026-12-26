using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.MapEvents;

/// <summary>Editor-authored places a Map keeps free. <see cref="PlaceSetRules"/> has them in full.</summary>
[GlobalClass]
public sealed partial class PlaceSetDefinition : Resource
{
    /// <summary>What for, in lowercase snake_case.</summary>
    [Export] public string Use { get; set; } = string.Empty;

    /// <summary>For whom each set is fair.</summary>
    [Export] public PlaceSharing Sharing { get; set; }

    /// <summary>How many sets are looked for.</summary>
    [Export] public int Sets { get; set; } = 1;

    /// <summary>With how many a Map has enough.</summary>
    [Export] public int LeastSets { get; set; }

    /// <summary>How many Build grid cells each place covers along x and along z.</summary>
    [Export] public int Cells { get; set; } = 8;

    /// <summary>How many cells of open ground stay free round it.</summary>
    [Export] public int ClearCells { get; set; }

    /// <summary>By how much one way may be shorter than another, in thousandths of the longer one.</summary>
    [Export] public int UnfairPerMille { get; set; }

    /// <summary>The shortest way to one, in thousandths of the shortest way between two Teams.</summary>
    [Export] public int LeastWayPerMille { get; set; }

    /// <summary>The longest one, likewise.</summary>
    [Export] public int MostWayPerMille { get; set; }

    /// <summary>The least distance from one to another, in metres.</summary>
    [Export] public int LeastSpacing { get; set; }

    /// <summary>True when something solid will stand on them, so that a way round is kept free.</summary>
    [Export] public bool IsClosed { get; set; }

    /// <summary>True for places that only get the ground left over once all else stands, so that the rest of the Map is as it would be without them.</summary>
    [Export] public bool IsLast { get; set; }

    public PlaceSetRules ToRecord() => new()
    {
        Use = new DefinitionId(Use),
        Sharing = Sharing,
        Sets = Sets,
        LeastSets = LeastSets,
        Cells = Cells,
        ClearCells = ClearCells,
        UnfairPerMille = UnfairPerMille,
        LeastWayPerMille = LeastWayPerMille,
        MostWayPerMille = MostWayPerMille,
        LeastSpacing = LeastSpacing,
        IsClosed = IsClosed,
        IsLast = IsLast,
    };
}
