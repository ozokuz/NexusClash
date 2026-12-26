using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A balloon between two Masts (<see cref="LinkKind.Balloon"/>).</summary>
public sealed class CargoBalloonTests
{
    private static readonly DefinitionId _mast = new("balloon_mast");
    private static readonly DefinitionId _wood = new("wood");

    /// <summary>A Sawmill far from every circle gets its Wood by air, over the heads of all. What it waits for is said in the chain of reasons.</summary>
    [Fact]
    public void ABalloonFeedsAPlaceThatNoRoadReaches()
    {
        (Match match, EntityId near, EntityId far) = Begin();
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(20f, 0f, 14f));
        match.Stores!.At(match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(20f, 0f, 24f)))!.Haulers = 1;
        TestColonies.WorkerBeside(match, mill, new Vector3(0f, 0f, 5f));
        TestColonies.Crew(match, mill);
        Assert.Equal(ReasonKind.LinkLacksGood, match.WhyStopped(match.GetBuilding(mill))!.Cause.Kind);
        TestResearch.Give(match, Assert.Single(match.WhyStopped(match.GetBuilding(mill))!.Helps));
        Assert.True(match.Stores.At(near)!.OnShelf!.LimitOf(match.Stores.IndexOf(_wood)) > 0);

        Assert.True(TestMatches.RunUntil(match, () => match.Links[0].Load != null, 60f));
        Assert.Null(match.FindGoodsError());
        Assert.Equal(ReasonKind.LinkBrings, match.WhyStopped(match.GetBuilding(mill))!.Cause.Kind);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, mill, StoreRole.InTray)[_wood] > 0, 90f));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>In the air it can be shot at, and only there. What it carried falls to the ground, and the next one takes a while.</summary>
    [Fact]
    public void AShotBringsItDownWithItsLoad()
    {
        (Match match, EntityId near, _) = Begin();
        TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, near, _wood, true));
        GoodsLink link = Assert.Single(match.Links);
        Assert.DoesNotContain(Seen(match).Links, seen => seen.InAir != null);
        Assert.True(TestMatches.RunUntil(match, () => link.Load != null && link.Moved > 60, 60f));
        DefinitionId archer = match.Definitions.Units.First(unit => unit.IsCombatUnit && unit.Weapon is { Magazine: not null }).Id;
        Vector3 under = Seen(match).Links.Single().InAir!.Value with { Y = 0f };
        EntityId shooter = match.SpawnUnit(SideId.Orange, archer, under + new Vector3(3f, 0f, 0f));
        match.SetAmmo(shooter, 99);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [shooter], link.Id)).Rejection);

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => link.TicksDown > 0, 20f, events));
        Assert.Contains(events.OfType<EntityDestroyed>(), gone => gone.Entity == link.Id);
        Assert.Contains(match.Piles, pile => pile.Good == _wood);
        Assert.Null(match.FindGoodsError());
        Assert.Equal(LinkTrouble.ShotDown, match.WhyIdle(link));
        Assert.True(TestMatches.RunUntil(match, () => link.IsMoving, 90f));
    }

    /// <summary>From the Omen on none takes off. A new Mast takes over a line when its player ties it.</summary>
    [Fact]
    public void ItStaysDownInAStormAndGoesWhereItsPlayerTiesIt()
    {
        (Match match, EntityId near, EntityId far) = Begin();
        TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, near, _wood, true));
        EntityId third = match.AddBuilding(SideId.Cyan, _mast, new Vector3(0f, 0f, -20f));
        Assert.True(match.FinishConstruction(match.AddBuilding(SideId.Cyan, _mast, new Vector3(8f, 0f, -20f), underConstruction: true)));
        Assert.Equal(2, match.Links.Count);
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.ShareCrew(SideId.Cyan, near, third)));
        Assert.Equal(third, Assert.Single(match.Links).OtherEnd(near));
        Assert.True(match.Stores!.At(third)!.OnShelf!.LimitOf(match.Stores.IndexOf(_wood)) > 0);
        Assert.Equal(OrderRejection.CannotJoin, TestResearch.Give(match, MatchOrder.ShareCrew(SideId.Cyan, near, TestColonies.HqOf(match))));

        match.StageWeather(WeatherPhase.Omen);
        TestResearch.Run(match, 20);
        Assert.False(match.Links[0].IsMoving);
        Assert.Equal(LinkTrouble.Grounded, match.WhyIdle(match.Links[0]));
    }

    private static (Match, EntityId Near, EntityId Far) Begin()
    {
        Match match = TestColonies.Begin(haulers: 2);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_wood, 80)]);
        EntityId near = Mast(new Vector3(-12f, 0f, 0f));
        EntityId far = Mast(new Vector3(20f, 0f, 8f));
        return (match, near, far);

        EntityId Mast(Vector3 at)
        {
            EntityId mast = match.AddBuilding(SideId.Cyan, _mast, at, underConstruction: true);
            Assert.True(match.FinishConstruction(mast));
            return mast;
        }
    }

    private static MatchView Seen(Match match) => Observer.Observe(match, Viewer.Of(SideId.Orange));
}
