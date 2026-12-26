using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// One Order waiting in a Unit's <see cref="UnitOrderQueue"/>: what to do (<see cref="Kind"/>),
/// where (<see cref="Point"/>, for a move) and to what (<see cref="Target"/>, by entity id, for an
/// attack, a Station, a Construction site, a Munitions Factory, a Pile or a building to Retrain at or crew), and
/// for a Retrain the job (<see cref="Definition"/>).
/// </summary>
public readonly record struct QueuedOrder(UnitOrderKind Kind, Vector3 Point, EntityId Target, float StoppingDistance, DefinitionId? Definition = null)
{
    /// <summary>True for an Order that never ends by itself (Assign to Station, Crew, Steal): it can only be a queue's last entry.</summary>
    public bool IsLooping => Kind is UnitOrderKind.AssignWorker or UnitOrderKind.Crew or UnitOrderKind.Steal;
}
