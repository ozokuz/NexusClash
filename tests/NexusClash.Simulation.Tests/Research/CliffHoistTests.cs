using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Cranes at the edge of a Cliff (<see cref="LinkKind.Hoist"/>), on a Map whose east half is a level higher and has no Ramp.</summary>
public sealed class CliffHoistTests
{
    private static readonly DefinitionId _hoist = new("cliff_hoist");

    /// <summary>What lies in the HQ below comes to a Depot above, though nobody can walk there; the crane goes on in a match that was joined halfway.</summary>
    [Fact]
    public void AHoistBringsGoodsUpWhereNobodyCanWalk()
    {
        Match match = Begin();
        EntityId hoist = match.AddBuilding(SideId.Cyan, _hoist, new Vector3(1f, 0f, -20f), BuildRotation.Deg270);
        EntityId foot = FootOf(match);
        match.Stores!.At(match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-9f, 0f, -20f)))!.Haulers = 2;
        EntityId above = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(9f, 0f, -20f));
        EntityId below = match.Buildings.First(building => building.Definition == TestColonies.Depot).Id;
        match.Stores.At(above)!.Haulers = 2;
        for (int i = 0; i < 2; i++)
        {
            TestColonies.WorkerBeside(match, above, new Vector3(4f, 0f, i * 2f));
            TestColonies.WorkerBeside(match, below, new Vector3(-4f, 0f, i * 2f));
        }

        match.StageGoods(below, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 60)]);
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, foot, TestColonies.Planks, true)));
        Assert.True(TestMatches.RunUntil(match, () => match.LinkAt(hoist)!.Load != null, 60f));
        Assert.Null(match.FindGoodsError());

        Match joined = Begin();
        joined.RestoreKeyframe(match.CaptureKeyframe());
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, above, StoreRole.Depot)[TestColonies.Planks] > 0, 60f));
        Assert.True(TestMatches.RunUntil(joined, () => TestColonies.In(joined, above, StoreRole.Depot)[TestColonies.Planks] > 0, 60f));
        Assert.Equal(match.ComputeStateHash(), joined.ComputeStateHash());
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>It needs the edge in front of it, and stands and falls with its foot.</summary>
    [Fact]
    public void AHoistStandsAtAnEdgeAndFallsWithItsFoot()
    {
        Match match = Begin();
        match.StageTechnologies(SideId.Cyan, [new("cliff_hoists")]);
        Assert.Equal(PlacementRejection.NeedsCliff, match.CheckPlacement(SideId.Cyan, _hoist, new Vector3(5f, 0f, 0f), BuildRotation.Deg270).Rejection);
        Assert.Equal(PlacementRejection.NeedsCliff, match.CheckPlacement(SideId.Cyan, _hoist, new Vector3(1f, 0f, 0f)).Rejection);
        Assert.Equal(PlacementRejection.NeedsCliff, match.CheckPlacement(SideId.Cyan, _hoist, new Vector3(-1f, 0f, 0f), BuildRotation.Deg90).Rejection);
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, _hoist, new Vector3(1f, 0f, 0f), BuildRotation.Deg270).Rejection);

        EntityId hoist = match.AddBuilding(SideId.Cyan, _hoist, new Vector3(1f, 0f, 0f), BuildRotation.Deg270);
        EntityId foot = FootOf(match);
        TestResearch.Give(match, MatchOrder.DebugDestroy(SideId.Cyan, foot));
        TestResearch.Run(match, 3);
        Assert.False(match.TryGetBuilding(hoist, out _));

        hoist = match.AddBuilding(SideId.Cyan, _hoist, new Vector3(1f, 0f, 0f), BuildRotation.Deg270);
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Cyan, FootOf(match))));
        TestResearch.Run(match, 3);
        Assert.DoesNotContain(match.Buildings, building => building.Id == hoist || building.Definition == match.Definitions.GetBuilding(_hoist).KnowHow!.Link!.Foot);
    }

    /// <summary>The road between two levels tells a Side of the idea; where there is no Cliff, nobody hears of it.</summary>
    [Fact]
    public void ARoadUpARampIsTheBreakthrough()
    {
        Match match = TestColonies.BeginOn(TestElevationMaps.TwoLevelMap());
        DefinitionId hoists = new("cliff_hoists");
        int whole = match.RightsOf(SideId.Cyan).Research![TestResearch.NumberOf(match, hoists)].Knowledge;
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-9f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(9f, 0f, 0f));
        TestResearch.Run(match, 2);
        Assert.Equal(whole, TestResearch.NoteOf(match, hoists).Price);
        match.StageRoad(RoadKind.Dirt, (25, 32), (38, 32));
        TestResearch.Run(match, 2);
        Assert.Equal((whole + 1) / 2, TestResearch.NoteOf(match, hoists).Price);

        Match flat = TestColonies.Begin();
        Assert.False(TestResearch.NotesOf(flat).Shown.Contains(TestResearch.NumberOf(flat, hoists)));
    }

    private static Match Begin() => TestColonies.BeginOn(TestElevationMaps.TwoLevelMap(withRamp: false));

    private static EntityId FootOf(Match match) => match.Buildings.Last(building => building.Definition == new DefinitionId("hoist_foot")).Id;
}
