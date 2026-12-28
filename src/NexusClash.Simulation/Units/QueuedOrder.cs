using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Units;

/// <summary>
/// One Order waiting in a Unit's <see cref="UnitOrderQueue"/>: what to do (<see cref="Kind"/>),
/// where (<see cref="Point"/>, for a move) and to what (<see cref="Target"/>, by entity id, for an
/// attack, a Station, where to bring Goods, a Construction site, a Munitions Factory, a Pile or a building to Retrain at or crew), and
/// for a Retrain the job or for a Carry the Good (<see cref="Definition"/>). A Carry also says where it fetches (<see cref="From"/>).
/// </summary>
public readonly record struct QueuedOrder(UnitOrderKind Kind, Vector3 Point, EntityId Target, float StoppingDistance, DefinitionId? Definition = null)
{
    /// <summary>The building a Carry fetches from; none for the nearest that has something, and for any other Order.</summary>
    public EntityId From { get; init; }

    /// <summary>The spot of the Map event for one that goes back there; 0 for any other Order.</summary>
    public int Spot { get; init; }

    /// <summary>The ground a Clear without a target is for; nothing for any other Order.</summary>
    public ClearArea Area { get; init; }

    /// <summary>True for an Order that never ends by itself (Assign to Station, Crew, and Steal except for a raider): it can only be a queue's last entry.</summary>
    public bool IsLooping => Kind is UnitOrderKind.AssignWorker or UnitOrderKind.Crew or UnitOrderKind.Steal;
}
