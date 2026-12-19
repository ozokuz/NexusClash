using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Where Goods are charged or deposited: the building doing it (if any) and the location. A per-Side
/// Stockpile ignores it; Long-mode local inventories will pick the inventory from it.
/// </summary>
/// <param name="Building">The building charging or receiving the Goods; <see cref="EntityId.None"/> when none (or until buildings have entity ids).</param>
/// <param name="Location">Where on the Map the Goods are charged or deposited.</param>
public readonly record struct GoodsContext(EntityId Building, Vector3 Location)
{
    /// <summary>No building and no location: everything the Side holds anywhere.</summary>
    public static GoodsContext SideWide => new(EntityId.None, Vector3.Zero);

    /// <summary>At <paramref name="location"/>, with no building named.</summary>
    public static GoodsContext At(Vector3 location) => new(EntityId.None, location);
}
