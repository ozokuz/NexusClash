using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A pipe between two buildings (<see cref="LinkKind.Pipe"/>).</summary>
public sealed class BuriedPipeTests
{
    private static readonly DefinitionId _end = new("pipe_end");
    private static readonly DefinitionId _grain = new("grain");

    /// <summary>Its trench lies open for all to see, and then one Good flows from the one building to the other, whoever hauls. Rivals don't see it any more, and with an end it is gone.</summary>
    [Fact]
    public void APipeCarriesOneGoodUnderTheGroundForEver()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(4f, 0f, 0f));
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(_grain, 40)]);
        Assert.Equal(PlacementRejection.NeedsHost, Checked(match, new Vector3(-10f, 0f, 10f)));
        EntityId first = EndBeside(match, hq);
        EntityId second = EndBeside(match, depot);
        GoodsLink pipe = Assert.Single(match.Links);
        Assert.Equal(LinkTrouble.BeingDug, Assert.Single(Seen(match).Links).Trouble);

        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, second, _grain, true)));
        Assert.Equal(OrderRejection.AlreadySet, TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, second, TestColonies.Mana, true)));
        TestResearch.Run(match, 5);
        Assert.Equal(0, TestColonies.In(match, depot, StoreRole.Depot)[_grain]);
        pipe.Dug = match.DigTicksOf(pipe);
        TestResearch.Run(match, 30);
        int there = TestColonies.In(match, depot, StoreRole.Depot)[_grain];
        int here = TestColonies.In(match, hq, StoreRole.Depot)[_grain];
        Assert.InRange(there, 1, here);
        Assert.InRange(here - there, 0, 3);
        Assert.Empty(Seen(match).Links);
        Assert.Null(match.FindGoodsError());
        match.GetBuilding(second).Conditions.Break();
        Assert.Equal(LinkTrouble.EndClosed, match.WhyIdle(pipe));
        match.GetBuilding(second).Conditions.Mend();

        Match other = TestColonies.Begin();
        other.RestoreKeyframe(match.CaptureKeyframe());
        TestResearch.Run(match, 3);
        TestResearch.Run(other, 3);
        Assert.Equal(match.ComputeStateHash(), other.ComputeStateHash());

        TestResearch.Give(match, MatchOrder.DebugDestroy(SideId.Cyan, depot));
        TestResearch.Run(match, 3);
        Assert.Empty(match.Links);
        Assert.False(match.TryGetBuilding(first, out _));
        Assert.False(match.TryGetBuilding(second, out _));
    }

    /// <summary>A rival who sees only the middle of a trench isn't told where it begins and where it leads.</summary>
    [Fact]
    public void ARivalSeesOnlyThePartOfATrenchInItsSight()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId first = EndBeside(match, TestColonies.HqOf(match));
        EntityId second = EndBeside(match, match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(26f, 0f, 0f)));
        (float west, float east) = (match.GetBuilding(first).Position.X, match.GetBuilding(second).Position.X);
        TestResearch.Run(match, 1);
        Assert.Empty(Seen(match).Links);

        match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Gathering != null).Id, new Vector3((west + east) * 0.5f, 0f, 6f));
        TestResearch.Run(match, 1);
        LinkView part = Assert.Single(Seen(match).Links);
        Assert.InRange(part.From.X, west + 2f, part.To.X);
        Assert.InRange(part.To.X, part.From.X + 2f, east - 2f);
    }

    private static PlacementRejection Checked(Match match, Vector3 at)
    {
        match.StageTechnologies(SideId.Cyan, [new("buried_pipes")]);
        return match.CheckPlacement(SideId.Cyan, _end, at).Rejection;
    }

    /// <summary>A finished end at the north wall of <paramref name="host"/>.</summary>
    private static EntityId EndBeside(Match match, EntityId host)
    {
        BuildingState building = match.GetBuilding(host);
        EntityId end = match.AddBuilding(SideId.Cyan, _end, building.Position + new Vector3(0.5f, 0f, (building.Footprint.Y * 0.5f) + 0.5f), underConstruction: true);
        Assert.True(match.FinishConstruction(end));
        return end;
    }

    private static MatchView Seen(Match match) => Observer.Observe(match, Viewer.Of(SideId.Orange));
}
