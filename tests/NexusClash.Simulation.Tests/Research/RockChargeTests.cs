using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Powder Charges: what they blow up, what that leaves, and who can walk there then.</summary>
public sealed class RockChargeTests
{
    private static readonly DefinitionId _charge = new("powder_charge");
    private static readonly DefinitionId _pylon = new("pylon");
    private static readonly Vector3 _besideRock = new(-2.5f, 0f, 0.5f);
    private static readonly Vector3 _west = new(-8f, 0f, 0f);
    private static readonly Vector3 _east = new(8f, 0f, 0f);

    [Fact]
    public void AChargeGoesOnlyBesideARock()
    {
        Match match = Begin();
        Assert.Equal(PlacementRejection.None, PreviewAt(match, _besideRock));
        foreach ((Vector3 at, PlacementRejection why) in new[] { (new Vector3(-2.5f, 0f, 20.5f), PlacementRejection.NeedsRock), (new Vector3(-7.5f, 0f, 0.5f), PlacementRejection.NeedsRock) })
        {
            Assert.Equal(why, PreviewAt(match, at));
            Assert.Equal(OrderRejection.NeedsRock, TestMatches.Place(match, SideId.Cyan, _charge, at).Rejection);
        }
    }

    /// <summary>
    /// The rock is the only stop in a wall of ridges. Once it is gone both the ground and what a view says of it are open, Stone lies there, nobody who had begun a second charge
    /// loses its powder, and a Keyframe brings all of it back.
    /// </summary>
    [Fact]
    public void TheRockIsGoneForGoodAndTheWayIsOpen()
    {
        Match match = Begin();
        Assert.False(match.Pathfinder.FindPath(_west, _east).IsComplete);
        EntityId second = TestMatches.Place(match, SideId.Cyan, _charge, _besideRock + new Vector3(0f, 0f, -1f)).Created;
        TestOrders.For(match, MatchOrderKind.Carry, TestColonies.WorkersOf(match)[..1], second);
        List<TickEvent> events = [];
        EntityId first = Set(match, events);

        Assert.True(match.Pathfinder.FindPath(_west, _east).IsComplete);
        Assert.Equal(new Vector3(0f, 0f, 0f), Assert.Single(events.OfType<RockBlownUp>()).Position);
        Assert.False(match.TryGetBuilding(first, out _));
        Assert.False(match.TryGetBuilding(second, out _));
        Assert.Contains(match.Piles, pile => pile.Good == TestColonies.Stone);
        Assert.Null(match.FindGoodsError());
        Assert.Equal(PlacementRejection.NeedsRock, PreviewAt(match, _besideRock));
        Assert.Equal(PlacementRejection.None, PlacementPreview.Check(Seen(match), match.Definitions, match.Settings, SideId.Cyan, _pylon, new Vector3(0.5f, 0f, 0.5f)).Rejection);
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, _pylon, new Vector3(0.5f, 0f, 0.5f)).Rejection);

        Match other = Begin();
        other.RestoreKeyframe(match.CaptureKeyframe());
        Assert.Equal(match.Pathfinder.FindPath(_west, _east).Corners, other.Pathfinder.FindPath(_west, _east).Corners);
        TestMatches.RunTicks(match, 60);
        TestMatches.RunTicks(other, 60);
        Assert.Equal(match.ComputeStateHash(), other.ComputeStateHash());
    }

    /// <summary>What lies in the ground is drawn once and for all, so it is the same whether somebody asked before the rock was gone or only after.</summary>
    [Fact]
    public void NothingComesToLieUnderARockThatIsGone()
    {
        Assert.Equal(HeardAfterwards(isAskedBefore: true), HeardAfterwards(isAskedBefore: false));

        static BuriedDeposit[] HeardAfterwards(bool isAskedBefore)
        {
            Match match = Begin("buildings.sounding_line.KnowHow.Sounder.ChancePercent=100", "buildings.sounding_line.KnowHow.Sounder.CellMetres=2");
            BuildingState line = match.GetBuilding(match.AddBuilding(SideId.Cyan, new DefinitionId("sounding_line"), new Vector3(-10f, 0f, 9f)));
            line.KnowHow.Strikes = 3;
            _ = isAskedBefore ? match.HeardFrom(line) : [];
            Set(match, []);
            return [.. match.HeardFrom(line)];
        }
    }

    /// <summary>Of what burns, the first that the Side has enough of. What it has too little of it leaves alone.</summary>
    [Fact]
    public void AChargeIsMadeOfWhatTheSideHas()
    {
        Match match = Begin();
        Assert.Equal(TestColonies.Mana, PowderOfNext(match, _besideRock));
        TestColonies.Empty(match, TestColonies.HqOf(match), TestColonies.Mana);
        Assert.Equal(new DefinitionId("coal"), PowderOfNext(match, _besideRock + new Vector3(0f, 0f, -1f)));

        static DefinitionId PowderOfNext(Match match, Vector3 at)
        {
            EntityId charge = TestMatches.Place(match, SideId.Cyan, _charge, at).Created;
            return Assert.Single(Seen(match).Buildings.Single(building => building.Id == charge).StoreFor(StoreRole.Site)!.Limits).Good;
        }
    }

    /// <summary>Nobody can study what the Map has no place for, and what needs it does without.</summary>
    [Fact]
    public void WhereNoRockStandsThereIsNothingToLearn()
    {
        Assert.True(IsShownOn(WalledMap()));
        Assert.False(IsShownOn(WalledMap(hasRock: false)));

        static bool IsShownOn(GeneratedMap map)
        {
            Match match = TestColonies.BeginOn(map);
            return TestResearch.NotesOf(match).Shown.Contains(TestResearch.NumberOf(match, new("blasting_powder")));
        }
    }

    private static Match Begin(params string[] changes)
    {
        Match match = TestColonies.BeginOn(WalledMap(), changes: changes);
        match.StageTechnologies(SideId.Cyan, [new("blasting_powder")]);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(new DefinitionId("coal"), 60)]);
        TestMatches.RunTicks(match, 1);
        return match;
    }

    private static EntityId Set(Match match, List<TickEvent> events)
    {
        EntityId[] workers = TestColonies.WorkersOf(match)[1..3];
        EntityId charge = TestMatches.Place(match, SideId.Cyan, _charge, _besideRock).Created;
        Assert.Equal(OrderRejection.None, TestColonies.Carry(match, workers, charge).Rejection);
        TestOrders.Queue(match, MatchOrderKind.Build, workers, charge);
        Assert.True(TestMatches.RunUntil(match, () => events.OfType<RockBlownUp>().Any(), 180f, events));
        return charge;
    }

    private static MatchView Seen(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan));

    private static PlacementRejection PreviewAt(Match match, Vector3 position) =>
        PlacementPreview.Check(Seen(match), match.Definitions, match.Settings, SideId.Cyan, _charge, position).Rejection;

    /// <summary>Two ridges from the edges to the middle with a rock of 4 m between them, or a gap.</summary>
    private static GeneratedMap WalledMap(bool hasRock = true)
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 30; x < 34; x++)
            {
                terrain.SetBlocked(terrain.Index(x, z), true);
            }
        }

        GeneratedObstacle[] obstacles =
        [
            new(new Vector3(0f, 0f, -17f), new Vector3(4f, 3f, 30f)), new(new Vector3(0f, 0f, 17f), new Vector3(4f, 3f, 30f)),
            .. hasRock ? [new GeneratedObstacle(Vector3.Zero, new Vector3(4f, 2f, 4f))] : System.Array.Empty<GeneratedObstacle>(),
        ];
        return new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-20f, 0f, 0f), new Vector3(20f, 0f, 0f), [], obstacles: obstacles);
    }
}
