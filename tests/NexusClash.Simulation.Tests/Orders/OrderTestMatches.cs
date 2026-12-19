using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Order helpers: submitting by id, and stand-ins for the match result and fog the game still answers.</summary>
internal static class OrderTestMatches
{
    public static OrderOutcome Submit(Match match, MatchOrderKind kind, SideId side, EntityId[] robots, EntityId target = default, uint tag = 0) =>
        match.Submit(side, MatchOrder.ForRobots(kind, side, Ids(robots), target.Value), new OrderTag(tag));

    public static OrderOutcome Move(Match match, SideId side, EntityId[] robots, Vector3 point, MatchOrderKind kind = MatchOrderKind.Move) =>
        match.Submit(side, MatchOrder.GroupMove(kind, side, Ids(robots), point, -1f, 0.5f));

    public static OrderOutcome Queue(Match match, MatchOrderKind kind, SideId side, EntityId[] robots, EntityId target = default, Vector3 point = default) =>
        match.Submit(side, MatchOrder.ForRobots(kind, side, Ids(robots), target.Value) with
        {
            Point = point,
            StoppingDistance = 0.5f,
            Value = MatchOrder.QueuedFlag,
        });

    public static OrderOutcome OnBuilding(Match match, MatchOrderKind kind, SideId side, EntityId building, int value = 0) =>
        match.Submit(side, MatchOrder.ForBuilding(kind, side, building.Value, value));

    public static int[] Ids(EntityId[] robots)
    {
        int[] ids = new int[robots.Length];
        for (int i = 0; i < robots.Length; i++)
        {
            ids[i] = robots[i].Value;
        }

        return ids;
    }
}

/// <summary>The match result as the game would answer it: set a Side Defeated or end the match.</summary>
internal sealed class FakeOrderQueries : IInterimOrderQueries
{
    public HashSet<SideId> Defeated { get; } = new();

    public bool HasMatchEnded { get; set; }

    public bool IsDefeated(SideId side) => Defeated.Contains(side);
}

/// <summary>Fog as the game would answer it: every entity in <see cref="Hidden"/> is hidden from every Side.</summary>
internal sealed class FakeFog : IInterimNodeQueries
{
    public HashSet<EntityId> Hidden { get; } = new();

    public bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ) => true;

    public bool CanTarget(SideId side, EntityId target) => !Hidden.Contains(target);

    public bool IsVisibleTo(SideId side, EntityId entity) => !Hidden.Contains(entity);

    public void Reveal(SideId side, EntityId entity, float seconds)
    {
    }

    public bool IsDepositVisible(EntityId deposit) => true;
}
