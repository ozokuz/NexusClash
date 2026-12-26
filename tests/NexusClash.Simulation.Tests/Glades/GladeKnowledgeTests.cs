using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What Sides know of Glades, and when: the second sign, what is inside, and news of others. Nothing gets out before.</summary>
public sealed class GladeKnowledgeTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _instruments = new("instruments");

    [Fact]
    public void AWorkerHearsTheSignAndInstrumentsNameWhatIsInside()
    {
        Match match = TestGlades.Begin(fogOfWar: true, changes: "modes.long_combined.Glades.ListenSeconds=5");
        EntityId[] workers = TestGlades.Workers(match, Cyan, 1);
        EntityId glade = TestGlades.Seen(match).Id;
        Assert.Equal((null, null), (TestGlades.Seen(match, Cyan).Sign, TestGlades.Seen(match, Cyan).Content));

        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, workers, glade)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, Cyan).Sign != null, 20f));
        Assert.Null(TestGlades.Seen(match, Cyan).Content);

        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_instruments, 5)]);
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, workers, glade, names: true)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, Cyan).Content != null, 60f));
        Assert.Equal((false, null, null), (TestGlades.Seen(match, Cyan).IsOpen, TestGlades.Seen(match, Orange).Sign, TestGlades.Seen(match, Orange).Content));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Two matches on one Map with other things in their Glades send a Guest the very same bytes.</summary>
    [Fact]
    public void AGuestIsNotSentWhatIsInAClosedGlade()
    {
        Match one = OnMap(eventSeed: 1);
        Match other = Enumerable.Range(2, 20).Select(OnMap).First(match => !ContentsOf(match).SequenceEqual(ContentsOf(one)));
        TestMatches.RunTicks(one, 60);
        TestMatches.RunTicks(other, 60);
        Assert.Equal(BytesFor(one, Orange), BytesFor(other, Orange));
        Assert.NotEqual(BytesFor(one, null), BytesFor(other, null));

        static DefinitionId[] ContentsOf(Match match) => [.. TestDeals.Seen(match, null).Glades!.All.Select(glade => glade.Content!.Id)];
    }

    /// <summary>Whoever gives the gift hears of others once the next Calm begins, and only that Side does.</summary>
    [Fact]
    public void AGiftTellsWhatIsInOthersAtTheNextCalm()
    {
        Match match = TestGlades.Begin(changes: ["modes.long_combined.Weather.CalmSeconds=60", "modes.long_combined.Weather.OmenSeconds=5", "modes.long_combined.Weather.StormSeconds=5"]);
        EntityId second = match.AddGlade(new Vector3(6f, 0f, 22f), TestGlades.WarmStove, TestGlades.Rockfall);
        EntityId[] workers = TestGlades.Workers(match, Cyan, 2);
        TestGlades.CutIn(match, Cyan, workers);
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        TestGlades.Choose(match, Cyan, camp, TestGlades.Gift);
        GoodAmount price = TestGlades.CampOf(match, Cyan).Needs[0];
        TestGlades.Bring(match, camp, price.Good, price.Amount);
        TestGlades.Crew(match, Cyan, camp, workers);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Content!.IsOver, 60f));

        bool wasStorm = false;
        Assert.True(TestMatches.RunUntil(
            match,
            () =>
            {
                WeatherPhase phase = TestDeals.Seen(match, Cyan).Weather!.Phase;
                bool isTold = Of(Cyan).Content != null;
                Assert.False(isTold && !wasStorm);
                wasStorm |= phase == WeatherPhase.Storm;
                return isTold;
            },
            90f));
        Assert.Equal(WeatherPhase.Calm, TestDeals.Seen(match, Cyan).Weather!.Phase);
        Assert.Equal((false, null), (Of(Cyan).IsOpen, Of(Orange).Content));

        GladeView Of(SideId side) => TestDeals.Seen(match, side).Glades!.Find(second)!;
    }

    /// <summary>A Weather cycle after it was opened the stove is cold: only stripping is left. A Keyframe plays on through it.</summary>
    [Fact]
    public void AColdStoveIsOnlyGoodForStripping()
    {
        string[] changes = ["modes.long_combined.Weather.CalmSeconds=60", "modes.long_combined.Weather.OmenSeconds=5", "modes.long_combined.Weather.StormSeconds=5"];
        Match match = TestGlades.Begin(changes: changes);
        EntityId[] workers = TestGlades.Workers(match, Cyan, 2);
        TestGlades.CutIn(match, Cyan, workers);
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, TestGlades.MoveIn));
        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestColonies.Begin(changes: changes), each => TestMatches.RunTicks(each, 75 * TickRate.TicksPerSecond));

        foreach (Match each in new[] { match, restored })
        {
            Assert.Equal((true, false), (TestGlades.Seen(each).Content!.HasClockRun, TestGlades.Seen(each).Content!.IsOver));
            Assert.Null(TestGlades.CampOf(each, Cyan).Choice);
            Assert.NotEqual(OrderRejection.None, TestGlades.Choose(each, Cyan, camp, TestGlades.MoveIn));
            Assert.Equal(OrderRejection.None, TestGlades.Choose(each, Cyan, camp, TestGlades.Strip));
        }
    }

    private static byte[] BytesFor(Match match, SideId? side)
    {
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, side is SideId own ? Viewer.Of(own) : Viewer.Spectator));
        return writer.ToArray();
    }

    /// <summary>A Long match with two Glades to choose from on the same Map each time.</summary>
    private static Match OnMap(int eventSeed)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord world = shipped.EnvironmentOrDefault(TestColonies.ForestWorld);
        EnvironmentRecord played = world.PlayedIn(TestColonies.Mode);
        MatchDefinitions definitions = shipped.ReachableBy([ShippedElarans.Id], played.RawResources.Select(raw => raw.Good), TestColonies.Mode, world);
        definitions = definitions.With(modes: [.. definitions.Modes.Select(mode => mode.Glades is not GladesRecord glades ? mode : mode with
        {
            // Who else lives here is drawn with the Event seed too, and no secret.
            Events = mode.Events! with { Peoples = null },
            Glades = glades with { Catalogue = [.. glades.Catalogue, glades.Catalogue[0] with { Id = new DefinitionId("test_glade"), Sign = new DefinitionId("test_sign") }] },
        })]);
        MatchModeRecord mode = definitions.ModeOrDefault(TestColonies.Mode);
        GeneratedMap map = TestMaps.Generate(world.Fit(TestMapSettings.Default, mode.Id), 4242, mode.ApplyTo(played.ApplyTo(TestMapRules.Shipped()))).Map!;
        return new Match(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = mode.Id, Environment = world.Id, Factions = [ShippedElarans.Id, ShippedElarans.Id], Map = map, FogOfWar = true, EventSeed = eventSeed },
            definitions,
            TestMaps.Pathfinder(map.Terrain));
    }
}
