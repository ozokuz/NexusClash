using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A match's Units as the match itself holds them, by entity id. The Host draws a node only for
/// a Unit its viewer sees, so a test that reaches a Unit out of sight (a LAN Guest's, an enemy in
/// the fog) goes through the match.
/// </summary>
public static class TestUnits
{
    /// <summary>The live Units of <paramref name="side"/>, in entity-id order, seen or not.</summary>
    public static List<UnitState> Of(MatchController match, SideId side) =>
        [.. match.Simulation!.Units.Where(unit => unit.IsAlive && unit.Side == side).OrderBy(unit => unit.Id)];

    /// <summary>Unit <paramref name="id"/> as the match holds it now.</summary>
    public static UnitState State(MatchController match, EntityId id)
    {
        AssertFound(match.Simulation!.TryGetUnit(id, out UnitState state), id);
        return state;
    }

    /// <summary>Where Unit <paramref name="id"/> stands in the match.</summary>
    public static Vector3 PositionOf(MatchController match, EntityId id) => State(match, id).Position.ToGodot();

    /// <summary>A move order for <paramref name="side"/>'s Units <paramref name="ids"/>, as the selection would send it.</summary>
    public static MatchOrder Move(SideId side, EntityId[] ids, Vector3 target, float spacing = 1f, float stoppingDistance = 0.5f) =>
        MatchOrder.GroupMove(MatchOrderKind.Move, side, ids, target.ToNumerics(), spacing, stoppingDistance);

    /// <summary>An order of <paramref name="kind"/> for <paramref name="side"/>'s Units <paramref name="ids"/> that joins their Order queues.</summary>
    public static MatchOrder Queued(
        MatchOrderKind kind, SideId side, EntityId[] ids, EntityId target, Vector3 point, float spacing = 1f, float stoppingDistance = 0.5f) =>
        MatchOrder.ForUnits(kind, side, ids, target) with
        {
            Point = point.ToNumerics(),
            Spacing = spacing,
            StoppingDistance = stoppingDistance,
            Value = MatchOrder.QueuedFlag,
        };

    private static void AssertFound(bool found, EntityId id)
    {
        if (!found)
        {
            throw new KeyNotFoundException($"The match holds no Unit {id.Value}.");
        }
    }
}
