using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>What has to hold for every Map event of Short Economy, as it is shipped and on a real Map: three Sides take part, one of them is bought meanwhile, and the match goes on.</summary>
public sealed class ShippedEventsTests
{
    private static readonly DefinitionId _mode = new("short_economy");
    private static readonly SideId[] _sides = [.. MatchFormats.Sides(MatchFormat.FreeForAllThree)];

    public static TheoryData<string> Events() => [.. ShippedDefinitions.Create().ModeOrDefault(_mode).Events!.Catalogue.Select(each => each.Id.Value)];

    [Theory]
    [MemberData(nameof(Events))]
    public void ItGoesOnWhenASideIsBoughtMeanwhile(string id)
    {
        Match match = Create(id);
        foreach (SideId side in _sides)
        {
            ScenarioStaging.AddNearHq(match, side, new DefinitionId("sawmill"), finished: true);
        }

        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest != null, 120));
        foreach (SideId side in _sides)
        {
            TestMatches.SetGoods(match, side, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 40))]);
            TakePart(match, side, match.CurrentEvent!);
        }

        TestMatches.RunTicks(match, 12 * TickRate.TicksPerSecond);
        if (TestMapEvents.Seen(match, SideId.Cyan).Current?.Contest is PlantStakesView walk)
        {
            Assert.Single(walk.Stakes.Select(stake => stake.Claims).Distinct());
        }

        foreach (SideId? seat in _sides.Cast<SideId?>().Append(null))
        {
            MapEventsView seen = TestMapEvents.Seen(match, seat);
            Assert.Equal(seen, Sent(match, seat).Events);
        }

        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, match.Mode.Economy!.Buyouts!.SharesNeeded);
        Match restored = TestKeyframes.AssertPlaysOn(match, () => Create(id), each => TestMatches.RunTicks(each, 5 * TickRate.TicksPerSecond));
        Assert.True(match.IsBranch(SideId.Orange));
        int held = SharesOf(match);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, 400));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.False(match.Outcome.IsOver);
        Assert.Equal(held, SharesOf(match));
        Assert.Equal(match.LastEvent, Sent(match, null).Events!.Last);
        Assert.NotNull(restored);
    }

    /// <summary>Everything one can do at it, with four Workers that stand there.</summary>
    private static void TakePart(Match match, SideId side, MapEventRun run)
    {
        if (run.Grounds.Count == 0)
        {
            return;
        }

        EntityId[] workers = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(side, TestMatches.Worker, match.GroundsForEvents[run.Grounds[0]].Position + new System.Numerics.Vector3((int)side * 1.5f, 0f, i * 1.5f)))];
        if (run.Contest is ITakesDeliveries takes && match.Definitions.Goods.FirstOrDefault(good => takes.Wants(match, good.Id)) is GoodRecord wanted)
        {
            TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, [workers[0]], run.Id, wanted.Id));
        }

        for (int choice = 0; choice < 3; choice++)
        {
            TestMatches.Order(match, side, MatchOrder.ChooseAtEvent(side, run.Id, choice, System.Numerics.Vector3.Zero));
        }

        TestMatches.Order(match, side, MatchOrder.FetchFromEvent(side, [workers[1]], run.Id, 0));
        TestMatches.Order(match, side, MatchOrder.AttendEvent(side, [workers[2]], run.Id, 0));
        TestMatches.Order(match, side, MatchOrder.AttendEvent(side, [workers[3]], run.Id, (int)side));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        TestMatches.Order(match, side, MatchOrder.BidAtEvent(side, run.Id, Credits.Of(100 - (10 * (int)side))));
    }

    private static int SharesOf(Match match) => _sides.Sum(of => _sides.Where(side => side != of).Sum(side => match.SharesOf(of)?.HeldBy(side) ?? 0));

    private static MatchView Sent(Match match, SideId? seat)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, TestDeals.Seen(match, seat));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }

    private static Match Create(string id)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.ModeOrDefault(_mode);
        DefinitionId mapEvent = new(id);
        bool isStep = mode.Events!.Stories.Any(story => story.First == mapEvent || story.Later.Contains(mapEvent));
        MapEventsRecord events = mode.Events with
        {
            Times = new CallTimesRecord(50, 900),
            Catalogue = [.. mode.Events.Catalogue.Where(each => isStep || each.Id == mapEvent).Select(each => each with { StaySeconds = 75 })],
            Stories = isStep ? mode.Events.Stories : [],
        };
        mode = mode with { Events = events, Economy = mode.Economy! with { Buyouts = mode.Economy.Buyouts! with { FinalCallSeconds = 3 }, Shares = mode.Economy.Shares! with { WaitSeconds = TestShares.WaitSeconds } } };
        MapGenerationRules rules = mode.ApplyTo(TestMapRules.Shipped()) with { Format = MatchFormat.FreeForAllThree };
        MapSettings settings = TestMapSettings.BuiltIn.First(preset => preset.Name == "Highlands").Map;
        GeneratedMap map = _map ??= WithoutFairGround(Enumerable.Range(1, 20).Select(seed => MapGenerator.Generate(settings, seed, rules).Map!).First(each => each.Reserved.Any(place => place.Use == events.ClosedRamp!.Use)), events);
        Match match = new(
            new MatchStartSettings(MatchFormat.FreeForAllThree, map.Seed) { Mode = _mode, Map = map, FogOfWar = true, EventSeed = 5 },
            shipped.With(modes: [mode]), new DotRecastPathfinder(map.Terrain));
        if (isStep)
        {
            match.StageStory(mapEvent, SideId.Cyan, match.GroundsForEvents[0].Position);
        }

        return match;
    }

    private static GeneratedMap WithoutFairGround(GeneratedMap map, MapEventsRecord events) => new(
        map.Settings, map.Seed, map.Attempt, map.Terrain, map.PlayerHq, map.OrangeHq, map.Clusters, map.Fairness, map.Obstacles, map.ExtraHqs,
        [.. map.Reserved.Where(place => place.Sharing != PlaceSharing.Everyone || events.Grounds.All(ground => ground.Use != place.Use))]);

    /// <summary>One with High ground and a closed Ramp. Its place for events that is fair for everyone is left out: an event has to do without one too.</summary>
    private static GeneratedMap? _map;
}
