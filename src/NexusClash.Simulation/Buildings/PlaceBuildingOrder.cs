using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>An order to start a Construction site of <paramref name="Definition"/> for <paramref name="Side"/> centred near <paramref name="Center"/>.</summary>
/// <param name="Tag">Chosen by whoever gives the order; its <see cref="OrderOutcome"/> carries it back.</param>
public sealed record PlaceBuildingOrder(int Tag, SideId Side, DefinitionId Definition, Vector3 Center);

/// <summary>What an order did: refused with a reason, or done, with the entity it made.</summary>
/// <param name="Tag">The order's tag.</param>
/// <param name="Rejection">Why it was refused; <see cref="PlacementRejection.None"/> when done.</param>
/// <param name="Created">The entity the order made; <see cref="EntityId.None"/> when refused.</param>
public readonly record struct OrderOutcome(int Tag, PlacementRejection Rejection, EntityId Created)
{
    public bool Succeeded => Rejection == PlacementRejection.None;
}
