using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>One crew for two buildings (<see cref="ShareCrews"/>).</summary>
public sealed class SharedCrewTests
{
    private static readonly DefinitionId _wood = new("wood");

    /// <summary>It works where there is something to work on and walks over when that is used up, while the other building stands still.</summary>
    [Fact]
    public void TheCrewWalksToWhicheverBuildingHasGoods()
    {
        Match match = Begin();
        EntityId first = Mill(match, 6f);
        EntityId second = Mill(match, 12f);
        Assert.Equal(OrderRejection.NeedsTechnology, Tie(match, first, second));
        match.StageTechnologies(SideId.Cyan, [TestResearch.First]);
        EntityId[] crew = TestColonies.Crew(match, first);
        match.StageGoods(first, StoreRole.InTray, [new GoodAmount(_wood, 4)]);
        match.StageGoods(second, StoreRole.InTray, [new GoodAmount(_wood, 4)]);

        Assert.Equal(OrderRejection.None, Tie(match, first, second));
        TestResearch.Run(match, 1);
        Assert.Equal(ProductionBlock.CrewNextDoor, BlockOf(match, second));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, second, crew), 90f));
        Assert.Equal(0, TestColonies.In(match, first, StoreRole.InTray)[_wood]);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, second, StoreRole.InTray)[_wood] == 0, 60f));

        // With nothing to do on either side it stays where it is, and an Order for one of them is an Order for both.
        TestResearch.Run(match, 60);
        Assert.True(TestColonies.AreInside(match, second, crew));
        match.StageGoods(first, StoreRole.InTray, [new GoodAmount(_wood, 4)]);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, first, crew), 30f));
    }

    /// <summary>The sign at a workshop tells a rival that it shares its crew, but not with which building behind the Fog.</summary>
    [Fact]
    public void ARivalLearnsOfTheOtherHalfOnlyOnceItSeesIt()
    {
        Match match = Begin(fogOfWar: true);
        match.StageTechnologies(SideId.Cyan, [TestResearch.First]);
        EntityId hidden = Mill(match, 6f);
        EntityId near = Mill(match, 12f);
        Tie(match, hidden, near);
        KnowHowView? Seen(EntityId mill) => Observer.Observe(match, Viewer.Of(SideId.Orange)).Buildings.SingleOrDefault(building => building.Id == mill)?.KnowHow;
        for (float z = 30f; Seen(near) == null; z -= 1f)
        {
            match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetBuilding(near).Position with { Z = z });
            TestMatches.RunTicks(match, 1);
        }

        Assert.Equal((true, EntityId.None), (Seen(near)!.IsTied, Seen(near)!.Partner));
        Assert.Null(Seen(hidden));
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetBuilding(hidden).Position + new Vector3(0f, 0f, 4f));
        TestMatches.RunTicks(match, 1);

        Assert.Equal(hidden, Seen(near)!.Partner);
    }

    /// <summary>Two crews never work in a tied pair: that of the second joins the first as far as there are places, and so does whoever is sent to either of them.</summary>
    [Fact]
    public void ATiedPairHasOneCrewUntilItIsUntied()
    {
        Match match = Begin();
        match.StageTechnologies(SideId.Cyan, [TestResearch.First]);
        EntityId first = Mill(match, 6f);
        EntityId second = Mill(match, 12f);
        EntityId far = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(24f, 0f, 24f));
        TestColonies.Crew(match, first);
        TestColonies.Crew(match, second);

        Assert.Equal(OrderRejection.CannotShareCrew, Tie(match, first, far));
        Assert.Equal(OrderRejection.CannotShareCrew, Tie(match, first, first));
        Assert.Equal(OrderRejection.CannotShareCrew, Tie(match, first, TestColonies.HqOf(match)));
        Assert.Equal(OrderRejection.None, Tie(match, first, second));
        Assert.Empty(match.UnitsInsideOf(second));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInsideOf(first).Count == 3, 20f));
        EntityId[] idle = TestColonies.WorkersOf(match)[..2];
        Assert.Equal(OrderRejection.CrewFull, TestOrders.For(match, MatchOrderKind.Crew, idle, second).Rejection);
        TestOrders.OnBuilding(match, MatchOrderKind.ReleaseCrew, second);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, idle, second).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, first, idle), 20f));

        Assert.Equal(OrderRejection.None, Tie(match, second, default));
        Assert.Null(match.GetBuilding(first).KnowHow.PartnerOrNull);
        TestColonies.Crew(match, second);
    }

    private static Match Begin(bool fogOfWar = false) => TestResearch.Begin([new() { Id = TestResearch.First, Knowledge = TestResearch.Knowledge, Effects = [new ShareCrews(ReachCells: 6, WaitSeconds: 3)] }], fogOfWar: fogOfWar);

    private static EntityId Mill(Match match, float z) => match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(0f, 0f, z));

    private static OrderRejection Tie(Match match, EntityId building, EntityId other) => TestResearch.Give(match, MatchOrder.ShareCrew(SideId.Cyan, building, other));

    private static ProductionBlock BlockOf(Match match, EntityId building) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(each => each.Id == building).Detail!.AutomaticFactory!.Block;
}
