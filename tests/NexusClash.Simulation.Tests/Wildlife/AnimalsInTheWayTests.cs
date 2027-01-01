using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>What is the same for every animal, whatever its habit: it makes way, it shows when the weather turns, and nothing of it is lost between two players.</summary>
public sealed class AnimalsInTheWayTests
{
    private static readonly WildlifeRecord _quiet = new()
    {
        Unit = TestWildlife.Strong.Id,
        Habit = new WaitsForLone { Radius = 0.1f, Reach = 0.1f, TogetherRadius = 1f },
        Count = 1,
        Sign = new AnimalSignRecord(Seconds: 10, Within: 16f),
    };

    [Fact]
    public void OneInTheOnlyGapOfAWallMakesWay()
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _quiet);
        Vector3 gap = new(4f, 0f, 0f);
        for (int z = -28; z <= 28; z += 4)
        {
            if (z != 0)
            {
                // Four metres of wall each, with one metre open in the middle.
                match.AddBuilding(SideId.Orange, TestColonies.Depot, new Vector3(gap.X, 0f, z + (z < 0 ? 1.5f : -1.5f)), BuildRotation.Deg90);
            }
        }

        match.StageWildlife(_quiet.Unit, gap);
        EntityId[] workers = TestColonies.WorkersOf(match);
        foreach (EntityId worker in workers)
        {
            TestOrders.Move(match, [worker], new Vector3(14f, 0f, 0f));
        }

        Assert.True(TestMatches.RunUntil(match, () => workers.All(id => match.GetUnit(id).Position.X > 8f), 60f), "The animal holds them up.");
    }

    [Fact]
    public void SomethingIsBuiltWhereAnAnimalStandsAndThePreviewKnowsIt()
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _quiet);
        match.StageWildlife(_quiet.Unit, new Vector3(-10f, 0f, 8f));
        Vector3 on = TestWildlife.Animals(match)[0].Position;
        BuildPlacement at = match.BuildGrid.Near(match.Definitions.GetBuilding(TestColonies.Depot), on);
        Assert.Equal(PlacementRejection.None, PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestColonies.Depot, at).Rejection);
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, at);
        Assert.True(placed.Succeeded, $"{placed.Rejection}");
        TestMatches.RunTicks(match, 60);
        BuildingState site = match.GetBuilding(placed.Created);
        Assert.True(Match.DistanceToEdge(site, TestWildlife.Animals(match)[0].Position) > 0f, "It stands in the site.");
    }

    [Fact]
    public void ItLeavesOpenGroundBeforeTheOmenAndComesBackAfterTheStorm()
    {
        Match match = TestWildlife.Begin(TestWildlife.Strong, _quiet);
        Vector3 home = new(4f, 0f, 4f);
        DepositState tree = match.GetDeposit(match.AddFill(match.Environment.Fills[0].Id, new Vector3(12f, 0f, 4f), FillDensity.Dense));
        match.StageWildlife(_quiet.Unit, home);
        match.StageWeather(WeatherPhase.Calm, secondsLeft: 12f);
        TestMatches.RunTicks(match, 20);
        Assert.Null(match.AnimalGroups[0].Refuge);
        TestMatches.RunTicks(match, 20 * 6);
        Assert.Equal(WeatherPhase.Calm, match.PhaseFor(SideId.Cyan));
        Assert.True(Vector3.Distance(TestWildlife.Animals(match)[0].Position, tree.Position) < 5f, "It knows nothing.");

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 0.1f);
        TestMatches.RunTicks(match, 200);
        Assert.True(Vector3.Distance(TestWildlife.Animals(match)[0].Position, home) < 3f, "It stayed away.");
    }

    [Fact]
    public void AMatchGoesOnFromAKeyframeWithItsAnimals()
    {
        WildlifeRecord herd = _quiet with { Habit = new WalksRound { Stops = 4, ShunRadius = 5f } };
        Match match = TestWildlife.Begin(TestWildlife.Shy, herd);
        match.StageWildlife(herd.Unit, new Vector3(0f, 0f, 20f));
        TestMatches.RunTicks(match, 100);
        Match restored = TestWildlife.Begin(TestWildlife.Shy, herd);
        restored.RestoreKeyframe(match.CaptureKeyframe());
        TestMatches.RunTicks(match, 300);
        TestMatches.RunTicks(restored, 300);
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }
}
