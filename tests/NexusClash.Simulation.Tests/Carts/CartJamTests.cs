using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Carts;

/// <summary>A ring of crossings with more Carts than it holds: it may be slow, but it never locks (ADR 0027).</summary>
public sealed class CartJamTests
{
    private const int Carts = 72;

    /// <summary>
    /// Every minute something arrives, and no Cart is given up, while Carts break on the ring, lose their Workers, whoever pulls them goes flat on
    /// the road and signs at crossings change. <paramref name="seed"/> says which and when.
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
        match.StageWeather(WeatherPhase.Calm, (minutes + 1) * 60f); // Carts wait out a Storm, which would hide a ring that locks.
        System.Random random = new(seed);
        System.Random flats = new(seed);
        int most = 0;
        for (int minute = 0; minute < minutes; minute++)
        {
            int arrived = 0;
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond; tick++)
            {
                if (tick % (10 * TickRate.TicksPerSecond) == 0)
                {
                    Disturb(match, random);
                    Flatten(match, flats);
                }

                int before = TestCarts.DeliveredBy(match);
                ScenarioKeyframes.Step(match);
                arrived += Math.Max(0, TestCarts.DeliveredBy(match) - before);
                most = Math.Max(most, match.Fleet!.Carts.Max(cart => cart.Waited));
            }

            Assert.True(arrived > 0, $"Nothing arrived in minute {minute + 1}: {State(match)}");
        }

        Assert.True(most < 4 * 60 * TickRate.TicksPerSecond, $"A Cart stood still for {most / TickRate.TicksPerSecond} s.");
        Assert.DoesNotContain(match.Fleet!.Carts, cart => cart.Activity == CartActivity.NoRoad);
        Assert.Contains(match.Units, unit => unit.IsFlat);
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

    /// <summary>Whoever pulls a Cart on the road goes flat there now and then, and another comes for it. All others stay full, as there is nowhere to charge so many.</summary>
    private static void Flatten(Match match, System.Random random)
    {
        foreach (UnitState unit in match.Units.Where(unit => !unit.IsFlat))
        {
            TestBatteries.SetCharge(match, unit.Id, 1000);
        }

        CartState cart = match.Fleet!.Carts[random.Next(match.Fleet.Carts.Count)];
        if (cart is { IsHarnessed: true, IsOnRoad: true })
        {
            TestBatteries.SetCharge(match, cart.Puller, 0);
            TestColonies.WorkerBeside(match, match.Fleet.Lines[random.Next(match.Fleet.Lines.Count)].From, new Vector3(0f, 0f, 4f));
        }
    }

    private static string State(Match match) => string.Join(", ", match.Fleet!.Carts.GroupBy(cart => (cart.Place, cart.Activity)).Select(group => $"{group.Count()} {group.Key}"));
}
