using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What has to hold for every Glade as it is shipped, in both modes and with each of its answers: Goods add up, Guests are told what the Host knows for them, and a Keyframe has all of it.</summary>
public sealed class ShippedGladesTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _short = new("short_economy");

    public static TheoryData<string> Long() => IdsIn(TestColonies.Mode);

    public static TheoryData<string> Short() => IdsIn(_short);

    /// <summary>A mode may leave a technology out, so nothing but this finds a name that no technology has.</summary>
    [Fact]
    public void WhatAGladeMakesCheaperCanBeLearned()
    {
        DefinitionId[] known = [.. ShippedDefinitions.Create().ModeOrDefault(TestColonies.Mode).Research!.Technologies.Select(technology => technology.Id)];
        Assert.All(GladesOf(TestColonies.Mode).Catalogue.SelectMany(glade => glade.AllEffects).OfType<CheapenTechnology>().SelectMany(effect => effect.Technologies), each => Assert.Contains(each, known));
    }

    [Theory]
    [MemberData(nameof(Long))]
    public void EveryAnswerFromACampAddsUp(string id)
    {
        foreach (GladeChoiceRecord choice in GladesOf(TestColonies.Mode).Get(new DefinitionId(id)).Choices.Where(choice => !choice.BeatsCreatures))
        {
            Match match = TestPerils.Opened(id, fogOfWar: true);
            if (choice.NeedsSecondLane)
            {
                TestGlades.CutIn(match, Orange, TestGlades.Workers(match, Orange, 3));
            }

            if (choice.Effects.Any(effect => effect is SettleCase))
            {
                match.StageHarm(Orange, Cyan, ShippedGoods.Wood, 5);
            }

            if (choice.Effects.Any(effect => effect is KeepGuardian))
            {
                match.StageTechnologies(Cyan, new DefinitionId("tame_guardians"));
            }

            if (choice.Effects.Any(effect => effect is EndDanger))
            {
                match.AddGlade(new Vector3(-24f, 0f, -20f), new("old_foundry"), TestGlades.Thicket, ring: 2);
                match.Glades[1].Open(match.Tick, Cyan);
                match.Glades[1].ClockEndsAt = match.Tick + (400 * TickRate.TicksPerSecond);
            }

            if (choice.Fighters > 0)
            {
                EntityId[] force = [.. Enumerable.Range(0, choice.Fighters).Select(i => match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Edge(Cyan) + new Vector3(-1f, 0f, i - 2f)))];
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.ForceGlade(Cyan, force, TestGlades.Seen(match).Id, choice.Id)).Rejection);
            }
            else
            {
                EntityId camp = TestGlades.AddCamp(match, Cyan);
                Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, choice.Id));
                foreach (GoodAmount price in TestPerils.Inside(match).Choices.Single(each => each.Id == choice.Id).Price)
                {
                    TestGlades.Bring(match, camp, price.Good, price.Amount);
                }

                TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, Cyan, TestGlades.Workers(match, Cyan, choice.MostCrew > 0 ? choice.MostCrew : SimMath.Max(1, choice.Crew)), camp));
            }

            if (choice.StormSeconds > 0)
            {
                TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
                match.StageWeather(WeatherPhase.Storm);
            }

            Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Count > 0 || match.Glades[0].HasClockRun, 400f), $"\"{choice.Id}\" was never answered.");
            Assert.Contains(TestPerils.Inside(match).Answers, answer => answer.Choice == choice.Id);
            Check(match, () => TestPerils.Closed(id, fogOfWar: true), choice.Id);
        }
    }

    /// <summary>A hunt can wake a Glade that nobody opens before its clock runs out.</summary>
    [Theory]
    [MemberData(nameof(Long))]
    public void AClockRunsOutInAShutGladeAsWell(string id)
    {
        if (GladesOf(TestColonies.Mode).Get(new DefinitionId(id)).Clock == null)
        {
            return;
        }

        Match match = TestPerils.Closed(id, fogOfWar: true);
        ((IEventHost)match).WakeGlade(new ContestResult([]), match.Glades[0].Danger);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].HasClockRun, 800f));
        Check(match, () => TestPerils.Closed(id, fogOfWar: true), new DefinitionId("nobody"));
    }

    [Theory]
    [MemberData(nameof(Short))]
    public void EveryAnswerFromACartAddsUp(string id)
    {
        foreach (GladeChoiceRecord? choice in GladesOf(_short).Get(new DefinitionId(id)).Choices.Append<GladeChoiceRecord?>(null))
        {
            Match match = Called(id);
            EntityId glade = match.Glades[0].Id;
            TestMapEvents.RunTo(match, 61);
            if (choice != null)
            {
                if (choice.Effects.Any(effect => effect is SettleCase))
                {
                    match.StageHarm(Orange, Cyan, good: null, 5000);
                }

                GladePriceRecord load = choice.Price.Count > 0 ? choice.Price[0] : new GladePriceRecord(ShippedGoods.Wood, 1);
                TestMatches.SetGoods(match, Cyan, [new GoodAmount(load.Good, load.Amount)]);
                EntityId party = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.SendSurvey(Cyan, party, glade, load.Good, load.Amount)).Rejection);
                Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOpen, 120f));
                Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, glade, choice.Id));
            }
            else
            {
                Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOver, 200f));
            }

            // Danger there is a cost for a while, and never a fight.
            Assert.All(match.Units.Where(unit => unit.Side != SideId.Neutral), unit => Assert.Equal(unit.MaxHp, unit.Hp));
            Check(match, () => Called(id), choice?.Id ?? new DefinitionId("nobody"));
            Assert.All(match.Units.Where(unit => unit.Side != SideId.Neutral), unit => Assert.Equal(unit.MaxHp, unit.Hp));
        }
    }

    private static void Check(Match match, System.Func<Match> create, DefinitionId choice)
    {
        Assert.True(match.FindGoodsError() == null, $"\"{choice}\": {match.FindGoodsError()}");

        // Moods are looked at once a second, and a match from a Keyframe looks at once.
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        foreach (SideId? seat in new SideId?[] { Cyan, Orange, null })
        {
            MatchView seen = TestDeals.Seen(match, seat);
            using PacketWriter writer = new();
            MatchViewCodec.Write(writer, seen);
            MatchView sent = MatchViewCodec.Read(new PacketReader(writer.ToArray()));
            Assert.Equal(seen.Glades, sent.Glades);
            Assert.Equal(seen.Units, sent.Units);
        }

        TestKeyframes.AssertPlaysOn(match, create, each => TestMatches.RunTicks(each, 5 * TickRate.TicksPerSecond));
        Assert.True(match.FindGoodsError() == null, $"\"{choice}\" later: {match.FindGoodsError()}");
    }

    private static Match Called(string id)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.ModeOrDefault(_short);
        mode = mode with { Events = null, Glades = mode.Glades! with { Catalogue = [mode.Glades!.Get(new DefinitionId(id))] } };
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = _short, MapSize = new Vector2(64f, 64f), FogOfWar = true, EventSeed = 5 }, shipped.With(modes: [mode]), TestMaps.FlatPathfinder(64, 64));
        match.AddGlade(new Vector3(2f, 0f, 0f), new DefinitionId(id), TestGlades.Thicket, cells: 10);
        return match;
    }

    private static GladesRecord GladesOf(DefinitionId mode) => ShippedDefinitions.Create().ModeOrDefault(mode).Glades!;

    private static TheoryData<string> IdsIn(DefinitionId mode) => [.. GladesOf(mode).Catalogue.Select(glade => glade.Id.Value)];
}
