using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// One load on its way: <see cref="Amount"/> of <see cref="Good"/> is reserved where <see cref="Carrier"/> fetches it and room for as much
/// where it goes. Once the Goods are picked up they are the carrier's cargo, <see cref="From"/> is none and only the room stays reserved.
/// </summary>
/// <param name="Carrier">The entity that carries it. It has one at a time.</param>
/// <param name="From">The building it fetches from, or the crate on the ground; none once the Goods are picked up.</param>
/// <param name="FromRole">Which store at <paramref name="From"/>; means nothing once the Goods are picked up.</param>
internal readonly record struct Haul(EntityId Carrier, DefinitionId Good, int Amount, EntityId From, StoreRole FromRole, EntityId To, StoreRole ToRole)
{
    public bool IsPickedUp => From.IsNone;

    /// <summary>True while its carrier is on its way to a crate on the ground: <see cref="From"/> is that crate, which no store holds.</summary>
    public bool IsFromGround => FromRole == StoreRole.Ground && !IsPickedUp;
}

/// <summary>What a Carry Order asks of a Unit, trip by trip.</summary>
/// <param name="From">The building it fetches from; none for the nearest that has something.</param>
/// <param name="To">The building it brings the Goods to.</param>
/// <param name="Good">What it carries; null for whatever is needed there.</param>
internal readonly record struct CarryAsk(EntityId From, EntityId To, DefinitionId? Good);
