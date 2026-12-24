using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>
/// Each phase runs Units in entity-id order (Sides in Seat order first), never in the order
/// Orders were given: the same Orders given in another order play out bit for bit the same.
/// </summary>
public sealed class IterationOrderTests
{
    [Fact]
    public void OrdersGivenInAnotherOrderPlayOutTheSame()
    {
        Assert.Equal(Run(reverse: false), Run(reverse: true));
    }

    [Fact]
    public void UnitsListInEntityIdOrder()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(0f, 0f, 4f));

        List<int> ids = new();
        foreach (UnitState unit in match.Units)
        {
            ids.Add(unit.Id.Value);
        }

        Assert.Equal(ids.Count, match.Units.Count);
        List<int> sorted = new(ids);
        sorted.Sort();
        Assert.Equal(sorted, ids);
    }

    private static List<ulong> Run(bool reverse)
    {
        Match match = TestMatches.OnFlatGround();
        List<EntityId> units = new();
        for (int i = 0; i < 8; i++)
        {
            SideId side = i % 2 == 0 ? SideId.Cyan : SideId.Orange;
            units.Add(match.SpawnUnit(side, TestMatches.CombatRobot, new Vector3(-10f + i * 0.9f, 0f, (i % 2) * 6f - 3f)));
        }

        // Head-on crossings, so avoidance between them matters.
        List<int> order = new();
        for (int i = 0; i < units.Count; i++)
        {
            order.Add(reverse ? units.Count - 1 - i : i);
        }

        foreach (int i in order)
        {
            Vector3 at = match.GetUnit(units[i]).Position;
            SideId side = match.GetUnit(units[i]).Side;
            match.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, [units[i]], new Vector3(-at.X, 0f, -at.Z), -1f, TestOrders.StoppingDistance));
        }

        List<ulong> hashes = new();
        for (int t = 0; t < 200; t++)
        {
            TestMatches.RunTicks(match, 1);
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }
}
