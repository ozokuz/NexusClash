using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Where Goods are charged or deposited: the building doing it (if any) and the location. A per-Side
/// Stockpile ignores it; <see cref="LocalStores"/> picks the trays and Depots from it.
/// </summary>
/// <param name="Building">The building charging or receiving the Goods; <see cref="EntityId.None"/> when none (or until buildings have entity ids).</param>
/// <param name="Location">Where on the Map the Goods are charged or deposited.</param>
public readonly record struct GoodsContext(EntityId Building, Vector3 Location)
{
    /// <summary>How far from the building Goods may come; what its Depot holds counts too unless this says otherwise.</summary>
    public GoodsReach Reach { get; init; }

    /// <summary>No building and no location: everything the Side holds anywhere.</summary>
    public static GoodsContext SideWide => new(EntityId.None, Vector3.Zero);

    /// <summary>At <paramref name="location"/>, with no building named.</summary>
    public static GoodsContext At(Vector3 location) => new(EntityId.None, location);
}

/// <summary>Which Goods count as being at a building.</summary>
public enum GoodsReach
{
    /// <summary>What lies at the building, then what lies in the Depot it belongs to.</summary>
    WithDepot = 0,

    /// <summary>Only what lies at the building.</summary>
    Building = 1,

    /// <summary>Only its In-tray: what a batch or a shot is made from.</summary>
    InTray = 2,
}
