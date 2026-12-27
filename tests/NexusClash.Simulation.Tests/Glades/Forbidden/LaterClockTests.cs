using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>Where It Is Later, and the Slow Hour out of it.</summary>
public sealed class LaterClockTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>A building of whoever settled there works three times as fast as the same one outside, and its crew is gone after the next Storm.</summary>
    [Fact]
    public void WhoeverWorksThereIsFastAndSoonOld()
    {
        Match match = TestPerils.Closed("later_clock");
        TestGlades.Answer(match, new("settle"));
        BuildingRecord works = match.FactionOf(Cyan).Buildings.Select(match.Definitions.GetBuilding).First(building => building is { Crew: not null, Housing: 0, IsHq: false } && building.Id != TestGlades.Camp);
        BuildingState inside = match.GetBuilding(match.AddBuilding(Cyan, works.Id, TestGlades.Middle + new Vector3(0f, 0f, -3f)));
        BuildingState outside = match.GetBuilding(match.AddBuilding(Cyan, works.Id, TestGlades.Middle + new Vector3(0f, 0f, -14f)));
        EntityId[] crew = Man(match, inside);
        Man(match, outside);
        Assert.Equal(3f, match.WorkSpeedOf(inside) / match.WorkSpeedOf(outside), 2);

        int before = TestPerils.PeopleOf(match, Cyan);
        match.Weather!.Turn(WeatherPhase.Storm, 40);
        TestMatches.RunTicks(match, 60);
        Assert.Equal(before - crew.Length, TestPerils.PeopleOf(match, Cyan));
    }

    /// <summary>A crew carries the danger of another Glade here: its clock is over, and what would have come of it never does. Everybody hears of it, but only who knows what is in the other hears what it was.</summary>
    [Fact]
    public void ADangerFromElsewhereIsOverHere()
    {
        Match match = TestPerils.Opened("later_clock", fogOfWar: true);
        Assert.Equal(OrderRejection.NoDangerRuns, Blocked(match, "dump"));
        match.AddGlade(new Vector3(-24f, 0f, -20f), new("old_foundry"), TestGlades.Thicket, ring: 2);
        GladeState other = match.Glades[1];
        other.Open(match.Tick, Cyan);
        other.ClockEndsAt = match.Tick + (200 * TickRate.TicksPerSecond);
        Assert.Equal(OrderRejection.None, Blocked(match, "dump"));

        TestPerils.Begin(match, "dump", 2);
        List<TickEvent> heard = [];
        Assert.True(TestMatches.RunUntil(match, () => heard.OfType<ForbiddenNews>().Any(), 90f, heard), "Nobody ever ended it.");
        other.NoteNamed(Cyan);
        Assert.Equal(new DefinitionId("old_foundry"), HeardBy(Cyan));
        Assert.Null(HeardBy(Orange));
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 300f, events);
        Assert.Empty(events.OfType<GladeBlasted>());
        Assert.True(other is { ClockEndsAt: null, HasClockRun: true });

        DefinitionId? HeardBy(SideId side) => Assert.IsType<ForbiddenNews>(Assert.Single(Observer.FilterEvents(heard.OfType<ForbiddenNews>(), null, match, Viewer.Of(side)))).Thing;
    }

    /// <summary>Its owner stops everything in a circle for a minute, and its own HQ with it. It can't do so again in the same cycle.</summary>
    [Fact]
    public void TheSlowHourStopsOnePlaceAndTheOwnersHq()
    {
        Match match = TestPerils.Closed("later_clock");
        TestGlades.Answer(match, new("stop"));
        EntityId relic = Assert.Single(TestPerils.Burdens(match)).Id;
        Assert.Equal(OrderRejection.InvalidOrder, Use(match, relic, default));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [TestGlades.Workers(match, Cyan, 1)[0]], relic)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => TestPerils.Burdens(match)[0].IsAtWork, 120f), "It never came home.");

        Vector3 place = new(-14f, 0f, 20f);
        UnitState victim = match.GetUnit(match.SpawnUnit(Cyan, TestPerils.Guard, place));
        EntityId attacker = match.SpawnUnit(Orange, TestPerils.Guard, place + new Vector3(1f, 0f, 0f));
        Assert.Equal(OrderRejection.None, Use(match, relic, place));
        int hp = victim.Hp;
        TestMatches.RunTicks(match, 50 * TickRate.TicksPerSecond);
        Assert.Equal(hp, victim.Hp);
        Assert.Equal(0f, match.WorkSpeedOf(match.Buildings.First(building => building.Side == Cyan && building.Definition == match.FactionOf(Cyan).Hq)));
        Assert.Equal(OrderRejection.StillResting, Use(match, relic, place));
        TestMatches.RunTicks(match, 25 * TickRate.TicksPerSecond);
        Assert.True(!victim.IsAlive || victim.Hp < hp || !match.Units.Any(unit => unit.Id == attacker));
    }

    /// <summary>In Short Economy the price of a Good stays as it is, however much is bought, and afterwards goes by what is there.</summary>
    [Fact]
    public void AFrozenPriceStaysWhateverIsBought()
    {
        Match match = TestGlades.BeginShort(new("later_clock"));
        TestGlades.AnswerShort(match, Cyan, new("stop"));
        EntityId relic = Assert.Single(TestPerils.Burdens(match)).Id;
        DefinitionId good = match.Market!.Goods[0].Id;
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.UseRelic(Cyan, relic, good: good)).Rejection);
        Credits price = match.Market.PriceOf(good);
        match.Market.Take(good, match.Market.ShelfOf(good) / 2);
        Assert.Equal(price, match.Market.PriceOf(good));
        TestMatches.RunTicks(match, 31 * TickRate.TicksPerSecond);
        Assert.True(match.Market.PriceOf(good) > price);
    }

    [Fact]
    public void ScholarsBringAPatentNobodyHas()
    {
        Match match = TestGlades.BeginShort(new("later_clock"));
        int before = match.AuctionHouse!.Patents.Count;
        TestGlades.AnswerShort(match, Cyan, new("scholars"));
        Assert.Equal(before + 1, match.AuctionHouse.Patents.Count);
        Assert.Equal(Cyan, match.AuctionHouse.Patents[^1].Owner);
    }

    private static OrderRejection Use(Match match, EntityId relic, Vector3 place) => TestMatches.Order(match, Cyan, MatchOrder.UseRelic(Cyan, relic, place)).Rejection;

    private static OrderRejection Blocked(Match match, string choice) => TestGlades.Seen(match, Cyan).Content!.Choices.First(each => each.Id.Value == choice).Blocked;

    private static EntityId[] Man(Match match, BuildingState building)
    {
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), building.Position + new Vector3(i - 0.5f, 0f, -3f)))];
        TestGlades.Crew(match, Cyan, building.Id, crew);
        return crew;
    }
}
