namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What every Unit and building destroyed near a Side of this Faction leaves on the ground, whoever owned
/// it: one Pile of <see cref="Good"/>, for whichever Side's Workers gather that Good and get there first.
/// Two Sides with the same rule near one wreck share its one Pile.
/// </summary>
public sealed record WreckageRecord
{
    /// <summary>The Good a Pile holds.</summary>
    public required DefinitionId Good { get; init; }

    /// <summary>How near the wreck the edge of a Unit or building of the Side must be, in metres.</summary>
    public float Range { get; init; }

    /// <summary>The share of all the Goods a building cost that it leaves, rounded down; of a Construction site's cost, the share built so far counts.</summary>
    public float BuildingShare { get; init; }

    /// <summary>The share of all the Goods a Unit cost to make or Retrain that it leaves, rounded down.</summary>
    public float UnitShare { get; init; }

    /// <summary>The least a Unit leaves, also one that cost nothing.</summary>
    public int UnitMinimum { get; init; }

    /// <summary>How long a Pile lies there.</summary>
    public float Seconds { get; init; }
}
