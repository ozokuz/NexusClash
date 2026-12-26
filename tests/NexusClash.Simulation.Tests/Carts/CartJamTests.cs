using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Carts;

/// <summary>A ring of crossings with more Carts than it holds: it may be slow, but it never locks (ADR 0026).</summary>
public sealed class CartJamTests
{
    private const int Carts = 72;

    /// <summary>
    /// Every minute something arrives, and no Cart is given up, while Carts break on the ring, lose their Workers and signs at crossings
    /// change. <paramref name="seed"/> says which and when.
    /// </summary>
    [Theory]
    [InlineData(1, 60f)]
    [InlineData(2, 10f)]
    [InlineData(3, 2f)]
    public void AFullRingOfCrossingsNeverLocks(int seed, float patience) => RunRing(seed, patience, minutes: 6);

    [Fact]
    [Trait("Category", "Soak")]
    public void AFullRingOfCrossingsNeverLocksInAnHour() => RunRing(seed: 4, patience: 10f, minutes: 60);

    private static void RunRing(int seed, float patience, int minutes)
    {
        Match match = TestCarts.Ring(Carts, patience);
        System.Random random = new(seed);
        int most = 0;
        for (int minute = 0; minute < minutes; minute++)
        {
            int arrived = 0;
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond; tick++)
            {
                if (tick % (10 * TickRate.TicksPerSecond) == 0)
                {
                    Disturb(match, random);
                }

                int before = TestCarts.DeliveredBy(match);
                ScenarioKeyframes.Step(match);
                arrived += Math.Max(0, TestCarts.DeliveredBy(match) - before);
                most = Math.Max(most, match.Fleet!.Carts.Max(cart => cart.Waited));
            }

            TestContext.Current.SendDiagnosticMessage($"DBG {seed} {minute}: arrived {arrived} most {most / 30} turned {match.Fleet!.Carts.Count(c => c.HasTurned)} meanwait {match.Fleet!.Carts.Average(c => c.Waited) / 30:0.0}: {State(match)}");
            System.IO.File.AppendAllText("/tmp/dbg171", $"DBG {seed} {minute}: arrived {arrived} most {most / 30} turned {match.Fleet!.Carts.Count(c => c.HasTurned)} meanwait {match.Fleet!.Carts.Average(c => c.Waited) / 30:0.0}: {State(match)}\n");
            foreach (CartState w in match.Fleet!.Carts.Where(c => c.Waited > 100 * 30 || c.Activity == CartActivity.NoRoad).Take(4))
            {
                System.IO.File.AppendAllText("/tmp/dbg171", $"DBG {seed} {minute}Z {w.Id} {TestCarts.Describe(w)} waited {w.Waited} behind {w.Behind} {(w.Behind.IsNone ? "" : TestCarts.Describe(match.Fleet.Find(w.Behind)!))} route {string.Join(' ', w.Route.Take(8).Select(c => $"{match.Roads!.CenterOf(c).X},{match.Roads.CenterOf(c).Z}{(match.Roads.IsJunction(c) ? "+" : "")}"))}\n");
            }

            Assert.True(arrived > 0, $"Nothing arrived in minute {minute + 1}: {State(match)}");
        }

        Assert.True(most < 6 * 60 * TickRate.TicksPerSecond, $"A Cart stood still for {most / TickRate.TicksPerSecond} s.");
    }

    private static void Disturb(Match match, System.Random random)
    {
        CartState cart = match.Fleet!.Carts[random.Next(match.Fleet.Carts.Count)];
        switch (random.Next(3))
        {
            case 0 when !cart.IsBroken:
                cart.BreakIn = 0f;
                break;
            case 1 when !cart.Puller.IsNone:
                match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [cart.Puller], cart.Position + new Vector3(2f, 0f, 0f), 0f, 0.4f));
                break;
            default:
                int[] crossings = [.. Enumerable.Range(0, match.Roads!.Codes.Length).Where(match.Roads.IsJunction)];
                (int x, int z) = TestRoads.CellOf(match, match.Roads.CenterOf(crossings[random.Next(crossings.Length)]));
                match.Submit(SideId.Cyan, MatchOrder.SetRightOfWay(SideId.Cyan, new BuildPlacement(x, z), random.Next(3) switch { 0 => null, 1 => true, _ => false }));
                break;
        }
    }

    private static string State(Match match) => string.Join(", ", match.Fleet!.Carts.GroupBy(cart => (cart.Place, cart.Activity)).Select(group => $"{group.Count()} {group.Key}"));
}
