using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tiers;

/// <summary>An HQ of a Side that grows for itself beside the main one.</summary>
internal sealed class ColonyState
{
    private SideId? _side;
    private int _open = -1;

    public SideId Side { get => _side!.Value; init => _side = value; }

    /// <summary>Its Tier and its HQ.</summary>
    public SideTier Growth { get; } = new();

    /// <summary>The technology that is open there and nowhere else, by its number in the tree; null for none.</summary>
    public int? Open { get => _open < 0 ? null : _open; init => _open = value ?? -1; }

    public static ColonyState Walked(IStateWalker walker, ColonyState? colony)
    {
        colony ??= new ColonyState();
        colony._side = AuctionHouse.WalkSide(walker, colony._side);
        walker.Walk(ref colony._open);
        colony.Growth.Walk(walker);
        return colony;
    }
}

/// <summary>What there is around a colony, counted once for all needs of its next Tier: everything nearer to its HQ than to any other of its Side.</summary>
/// <param name="HalfPlaces">What its people take of the Unit cap; at least as much as those take that it has to be ready for.</param>
/// <param name="Eaters">How many they are, or how many it has to be ready for.</param>
internal readonly record struct ColonyLife(EntityId Hq, int HalfPlaces, int Eaters, int Beds, int Meals, int Homes, int UpgradedHomes);
