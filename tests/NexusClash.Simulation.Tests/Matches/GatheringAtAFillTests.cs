using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>How the Workers of a Station live off a fill (<see cref="FillRecord"/>), on 32 m of flat ground.</summary>
public sealed class GatheringAtAFillTests
{
    private const ulong Guest = 2;
    private const int Load = 10;

    // Two and a half loads, so that whoever walks home once a piece is gone would often carry a scrap.
    private static readonly FillRecord _grove = new()
    {
        Id = new DefinitionId("grove"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(30, 25),
        Medium = new(45, 25),
        Dense = new(60, 25),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 20f,
        IsGathered = true,
        StationReach = 15f,
    };

    private static readonly FillRecord _scree = _grove with { Id = new DefinitionId("scree"), IsGathered = false, StationReach = 0f };

    [Fact]
    public void WorkersTakeAWoodBackRingByRingAndBringOnlyWholeLoads()
    {
        var at = new Vector3(-0.5f, 0f, -9.5f);
        Match match = NewMatch();
        EntityId[] trees = [.. from z in Enumerable.Range(0, 6) from x in Enumerable.Range(0, 10) select match.AddFill(_grove.Id, new Vector3(-14.5f + (3f * x), 0f, -0.5f + (3f * z)), FillDensity.Dense)];
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, at);
        EntityId[] workers = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-6f + (3f * i), 0f, -6f)))];
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, workers, station).Succeeded);

        List<int> brought = [];
        int[] carried = new int[workers.Length];
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            for (int i = 0; i < workers.Length; i++)
            {
                int now = match.GetUnit(workers[i]).Gathering!.CargoAmount;
                if (now == 0 && carried[i] > 0)
                {
                    brought.Add(carried[i]);
                }

                carried[i] = now;
            }

            return trees.Count(tree => match.GetDeposit(tree).IsDepleted) >= 12;
        }, 240f));

        Assert.All(brought, load => Assert.Equal(Load, load));
        float Away(EntityId tree) => Vector3.Distance(match.GetDeposit(tree).Position, at);
        float furthestGone = trees.Where(tree => match.GetDeposit(tree).IsDepleted).Max(Away);
        float nearestLeft = trees.Where(tree => !match.GetDeposit(tree).IsDepleted).Min(Away);
        Assert.InRange(furthestGone, 0f, nearestLeft + (2f * _grove.Footprint.X));
    }

    /// <summary>A wall of scree over the Map, open only at its far end: the piece right behind it is nearest to the Station, but comes last. One walled in on all sides is never reached.</summary>
    [Fact]
    public void WorkersPassOverWhatIsWalledInAndLeaveWhatTakesALongWayRoundForLast()
    {
        Match match = NewMatch();
        for (float x = -14.5f; x < 13f; x += 3f)
        {
            match.AddFill(_scree.Id, new Vector3(x, 0f, 2.5f), FillDensity.Dense);
        }

        foreach (Vector3 wall in new[] { new Vector3(-11.5f, 0f, -14.5f), new Vector3(-14.5f, 0f, -11.5f), new Vector3(-11.5f, 0f, -11.5f) })
        {
            match.AddFill(_scree.Id, wall, FillDensity.Dense);
        }

        EntityId walledIn = match.AddFill(_grove.Id, new Vector3(-14.5f, 0f, -14.5f), FillDensity.Dense);
        EntityId behind = match.AddFill(_grove.Id, new Vector3(-8.5f, 0f, 5.5f), FillDensity.Dense);
        EntityId before = match.AddFill(_grove.Id, new Vector3(4.5f, 0f, -5.5f), FillDensity.Dense);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-8.5f, 0f, -4.5f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-6f, 0f, -4f));

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.Equal(before, match.GetUnit(worker).Gathering!.Deposit);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(before).IsDepleted, 90f));
        Assert.Equal(_grove.Dense.Amount, match.GetDeposit(behind).RemainingYield);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.Phase == GatheringPhase.Idle, 240f));
        Assert.True(match.GetDeposit(behind).IsDepleted);
        Assert.Equal(_grove.Dense.Amount, match.GetDeposit(walledIn).RemainingYield);
    }

    /// <summary>The preview of a Station counts pieces as far as its Workers go for them, and other Deposits only as far as for those. What the Team didn't find, or saw no change of, it doesn't tell, to a Guest neither.</summary>
    [Fact]
    public void AStationsSupplyIsWhatItsTeamKnowsOfWithinReach()
    {
        var planned = new Vector3(-9.5f, 0f, 0.5f);
        Match match = NewMatch(fogOfWar: true);
        EntityId near = match.AddFill(_grove.Id, new Vector3(-3.5f, 0f, 0.5f), FillDensity.Dense);
        match.AddFill(_grove.Id, new Vector3(4.5f, 0f, 0.5f), FillDensity.Dense);
        match.AddFill(_scree.Id, new Vector3(-3.5f, 0f, 4.5f), FillDensity.Dense);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(4f, 0f, 4f), 50);
        EntityId unfound = match.AddFill(_grove.Id, new Vector3(-9.5f, 0f, -12.5f), FillDensity.Dense);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 5f));
        match.Fog.Refresh();
        SnapshotOutbox host = new();
        SnapshotInbox guest = new();
        StationSupply Supply()
        {
            MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
            host.Begin([Guest]);
            var own = StationSupply.At(view, match.Definitions, match.Settings, TestMatches.OreStation, planned);
            Assert.Equal(own, StationSupply.At(guest.Read(host.Next(Guest, view, [])).View, match.Definitions, match.Settings, TestMatches.OreStation, planned));
            return own;
        }

        Assert.Equal(new StationSupply(2, 50), Supply());

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, scout));
        TestMatches.RunTicks(match, TestRecipes.Ticks(2f));
        match.ExtractFromDeposit(near, 10);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(new StationSupply(2, 50), Supply());

        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-9.5f, 0f, -6f));
        match.Fog.Refresh();
        Assert.True(match.Fog.TeamOf(SideId.Cyan).HasDiscoveredDeposit(unfound));
        Assert.Equal(new StationSupply(3, 65), Supply());
    }

    private static Match NewMatch(bool fogOfWar = false) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        environments: [TestMatches.Forest with { Fills = [_grove, _scree] }]));
}
