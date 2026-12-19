using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>A Bot Deconstructs a Resource Station once no Deposit is left in its range; it never Demolishes.</summary>
public sealed class BotDepletedStationTests
{
    private const int Seed = 4242;
    private static readonly DefinitionId _woodStation = new("wood_station");
    private const float StationRange = 12f;

    [Fact]
    public void ABotDeconstructsAStationWhoseDepositsRanOut()
    {
        MatchRunner runner = BotMatches.Create(Seed);
        Match match = runner.Match;
        List<AppliedOrder> applied = new();
        BuildingState? station = null;
        for (int tick = 0; tick < 180 * TickRate.TicksPerSecond && station == null; tick++)
        {
            applied.AddRange(runner.Step().Applied);
            station = match.Buildings.FirstOrDefault(b => b.Side == SideId.Orange && b.IsOperational && b.Definition == _woodStation);
        }

        Assert.NotNull(station);
        foreach (DepositState deposit in match.Deposits)
        {
            if (deposit.Good == RawResourceType.Wood && Horizontal(deposit.Position, station!.Position) <= StationRange)
            {
                match.ExtractFromDeposit(deposit.Id, deposit.RemainingYield);
            }
        }

        bool removed = false;
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && !removed; tick++)
        {
            applied.AddRange(runner.Step().Applied);
            removed = !match.TryGetBuilding(station!.Id, out BuildingState left) || !left.IsAlive;
        }

        Assert.True(removed, "The depleted Wood Station still stands.");
        Assert.Contains(applied, a => a.Phase == MatchOrderPhase.Bots && a.Order.Kind == MatchOrderKind.Deconstruct && a.Order.Target == station!.Id.Value);
        Assert.DoesNotContain(applied, a => a.Order.Kind == MatchOrderKind.Demolish);
    }

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
