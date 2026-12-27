using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of a building whose crew hears what lies under the ground; <see cref="SounderRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SounderDefinition : Resource
{
    /// <summary>How many strikes it makes in one place, how long a full crew takes for each, and how much farther each hears, in metres.</summary>
    [Export] public int Strikes { get; set; }
    [Export] public int StrikeSeconds { get; set; }
    [Export] public float ReachPerStrike { get; set; }

    /// <summary>How long a full crew takes to dig a Deposit open.</summary>
    [Export] public int DigSeconds { get; set; }

    /// <summary>In each square of so many metres lies a buried Deposit with this chance in percent.</summary>
    [Export] public int CellMetres { get; set; }
    [Export] public int ChancePercent { get; set; }

    /// <summary>How much each holds, as a share of what an ordinary Deposit of its Good does.</summary>
    [Export] public float YieldShare { get; set; }

    /// <summary>To what the place of a strike is rounded for other Teams, in metres.</summary>
    [Export] public float HeardWithin { get; set; }

    public SounderRecord ToRecord() => new()
    {
        Strikes = Strikes,
        StrikeSeconds = StrikeSeconds,
        ReachPerStrike = ReachPerStrike,
        DigSeconds = DigSeconds,
        CellMetres = CellMetres,
        ChancePercent = ChancePercent,
        YieldShare = YieldShare,
        HeardWithin = HeardWithin,
    };
}
