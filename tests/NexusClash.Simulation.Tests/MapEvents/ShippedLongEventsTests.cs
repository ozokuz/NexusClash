using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>What has to hold for every Map event of Long Combined, as it is shipped and on a Map as the generator makes it: it is held, everybody can do something there, no Good appears or vanishes, and it ends.</summary>
public sealed class ShippedLongEventsTests
{
    private static readonly DefinitionId _mode = new("long_combined");
    private static readonly SideId[] _sides = [SideId.Cyan, SideId.Orange];

    public static TheoryData<string> Events() => [.. ShippedDefinitions.Create().ModeOrDefault(_mode).Events!.Catalogue.Select(each => each.Id.Value)];

    [Theory]
    [MemberData(nameof(Events))]
    public void ItIsHeldOnAGeneratedMapAndEnds(string id)
    {
        Match match = Create(id);
        LayABusyRoad(match);
        ScenarioStaging.CallNextEvent(match);
        Assert.Equal(id, match.CurrentEvent!.Event.Value);
        foreach (SideId side in _sides)
        {
            TakePart(match, side, match.CurrentEvent!);
        }

        TestLongEvents.Run(match, 20f);
        foreach (SideId? seat in _sides.Cast<SideId?>().Append(null))
        {
            Assert.Equal(TestMapEvents.Seen(match, seat), Sent(match, seat).Events);
        }

        TestKeyframes.AssertPlaysOn(match, () => Create(id), each => TestMatches.RunTicks(each, 5 * TickRate.TicksPerSecond));
        match.StageWeather(WeatherPhase.Omen, 2f, match.Weather!.Number);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, 500f), "It never closed.");
        TestLongEvents.Run(match, 3f);
        Assert.False(match.Outcome.IsOver);
    }

    /// <summary>The Colossus and the dam stay where they are for the rest of the match. In a free-for-all the common ground has the only place that is as far from everybody, so they are in nobody's deck.</summary>
    [Fact]
    public void AnEventWithoutThePlaceItNeedsIsNotInTheDeck()
    {
        Match match = ScenarioBuilder.OnGeneratedMap(5, MatchFormat.FreeForAllFour).InMode(_mode).InWorld(LargeLongMatch.Forest).Build().Match;
        MapEventRecord[] own = [.. match.Definitions.ModeOrDefault(_mode).Events!.Catalogue.Where(each => each.Use != null && match.GroundsForEvents.All(ground => ground.Use != each.Use))];

        Assert.NotEmpty(own);
        Assert.NotEmpty(match.EventDeck);
        Assert.Empty(match.EventDeck.Intersect(own));
    }

    /// <summary>On two Maps where the place at the right distance lies on ground that nothing leads to.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(57)]
    public void AWorkerCanWalkToEachClueAboutTheHeir(int seed)
    {
        Match match = Create("the_heir", seed);
        ScenarioStaging.CallNextEvent(match);
        Vector3 heir = match.GroundsForEvents[match.CurrentEvent!.Grounds[0]].Position;
        for (int clue = 2; clue < 5; clue++)
        {
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.AttendEvent(SideId.Cyan, TestLongEvents.Units(match, SideId.Cyan, 1, heir), match.CurrentEvent.Id, clue)).Rejection);
        }
    }

    /// <summary>Everything one can do there, by people who stand at it.</summary>
    private static void TakePart(Match match, SideId side, MapEventRun run)
    {
        Vector3 place = match.GroundsForEvents[run.Grounds[0]].Position + new Vector3((int)side * 1.5f, 0f, 0f);
        EntityId depot = ScenarioStaging.AddNearHq(match, side, TestColonies.Depot, finished: true);
        if (run.Contest is ITakesDeliveries takes)
        {
            foreach (GoodRecord wanted in match.Definitions.Goods.Where(good => takes.Wants(match, good.Id)).Take(2))
            {
                match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(wanted.Id, 10)]);
                TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, TestLongEvents.Units(match, side, 1, place), run.Id, wanted.Id));
            }
        }

        for (int spot = 0; spot < 2; spot++)
        {
            TestMatches.Order(match, side, MatchOrder.AttendEvent(side, TestLongEvents.Units(match, side, 4, place), run.Id, spot));
        }

        for (int choice = 0; choice < 3; choice++)
        {
            TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, run.Id, choice, Vector3.Zero));
        }
    }

    /// <summary>From the HQ of the first Side to a Depot along X or Z, wherever there is room for it, with a line and Carts.</summary>
    private static void LayABusyRoad(Match match)
    {
        EntityId hq = match.Buildings.First(building => building.Side == SideId.Cyan && building.Definition == match.FactionOf(SideId.Cyan).Hq).Id;
        EntityId depot = ScenarioStaging.AddNearHq(match, SideId.Cyan, TestColonies.Depot, finished: true);
        (int X, int Z) from = CellOf(match, hq);
        (int X, int Z) to = CellOf(match, depot);
        match.StageRoad(RoadKind.Dirt, from, (to.X, from.Z));
        match.StageRoad(RoadKind.Dirt, (to.X, from.Z), to);
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(TestLongEvents.Planks, 60)]);
        match.AddLine(SideId.Cyan, hq, depot, TestLongEvents.Planks, null, 2);
        match.AddCart(SideId.Cyan, hq);
    }

    private static (int X, int Z) CellOf(Match match, EntityId building)
    {
        match.Roads!.Grid.TryCellAt(match.Buildings.First(each => each.Id == building).Position, out int x, out int z);
        return (x, z);
    }

    private static MatchView Sent(Match match, SideId? seat)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, TestDeals.Seen(match, seat));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }

    private static Match Create(string id, int seed = StageScenarios.DefaultSeed)
    {
        DefinitionId mapEvent = new(id);
        MapEventsRecord events = ShippedDefinitions.Create().ModeOrDefault(_mode).Events!;
        DefinitionId world = events.Get(mapEvent).Environments.FirstOrDefault(LargeLongMatch.Forest);
        MatchFormat format = events.Get(mapEvent).Formats.FirstOrDefault(MatchFormat.OneVsOne);
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(seed, format).InMode(_mode).InWorld(world).WithFactions([.. MatchFormats.Sides(format).Select(_ => ShippedElarans.Id)])
            .AtTier(SideId.Cyan, LongTiers.Capital).AtTier(SideId.Orange, LongTiers.Town);
        if (!events.Stories.Any(story => story.First == mapEvent || story.Later.Contains(mapEvent)))
        {
            return builder.WithFirstEvent(mapEvent).Build().Match;
        }

        // A story never begins as the first thing in a match, and its later steps are no cards.
        Match match = builder.Build().Match;
        match.StageStory(mapEvent, SideId.Cyan, match.GroundsForEvents[0].Position);
        return match;
    }
}
