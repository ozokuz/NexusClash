using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Sounders (<see cref="SounderRecord"/>): everybody hears a strike, only the crew's Team what lies there.</summary>
public sealed class SoundingTests
{
    private static readonly DefinitionId _line = new("sounding_line");

    [Fact]
    public void EachStrikeHearsFartherAndEverybodyHearsItButOnlyItsTeamKnowsWhereAndWhatItFound()
    {
        Match match = TestColonies.Begin(fogOfWar: true, changes: "buildings.sounding_line.KnowHow.Sounder.ChancePercent=100");
        (EntityId line, List<TickEvent> events) = (Crewed(match), []);
        Assert.Empty(Heard(match, line));

        List<int> counts = [];
        for (int strike = 1; strike <= 3; strike++)
        {
            Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(line).KnowHow.Strikes == strike, 120f, events), "It never struck.");
            counts.Add(Heard(match, line).Count);
        }

        Assert.True(counts[0] < counts[1] && counts[1] < counts[2], string.Join(" ", counts));
        GroundStruck[] struck = [.. events.OfType<GroundStruck>()];
        Assert.Equal(3, struck.Length);
        GroundStruck own = Assert.IsType<GroundStruck>(Assert.Single(Observer.FilterEvents([struck[0]], null, match, Viewer.Of(SideId.Cyan))));
        GroundStruck rival = Assert.IsType<GroundStruck>(Assert.Single(Observer.FilterEvents([struck[0]], null, match, Viewer.Of(SideId.Orange))));
        Assert.Equal((SideId.Cyan, match.GetBuilding(line).Position), (own.Side, own.Position));
        Assert.Equal((SideId.Neutral, EntityId.None), (rival.Side, rival.Building));
        Assert.NotEqual(own.Position, rival.Position);
        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);
        Assert.Equal(3, match.GetBuilding(line).KnowHow.Strikes);
    }

    [Fact]
    public void WhatTheCrewDigsOpenIsADepositLikeAnyOther()
    {
        Match match = TestColonies.Begin(fogOfWar: true, changes: "buildings.sounding_line.KnowHow.Sounder.ChancePercent=100");
        EntityId line = Crewed(match);
        Assert.Equal(OrderRejection.NothingBuried, TestOrders.OnBuilding(match, MatchOrderKind.DigUp, line, 5).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => Heard(match, line).Count > 1, 120f), "It heard nothing.");
        IReadOnlyList<BuriedDeposit> heard = Heard(match, line);
        BuriedDeposit covered = heard[0];
        BuriedDeposit free = heard[^1];
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, covered.Position);
        Assert.Equal(OrderRejection.BuiltOver, TestOrders.OnBuilding(match, MatchOrderKind.DigUp, line, covered.Cell).Rejection);

        Assert.Equal(OrderRejection.None, TestOrders.OnBuilding(match, MatchOrderKind.DigUp, line, free.Cell).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Deposits.Count > 0, 180f), "Nobody dug.");
        DepositState deposit = Assert.Single(match.Deposits);
        Assert.Equal((free.Good, free.Position, free.Yield), (deposit.Good, deposit.Position, deposit.RemainingYield));
        Assert.DoesNotContain(Heard(match, line), buried => buried.Cell == free.Cell);
        Assert.Contains(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Deposits, seen => seen.Id == deposit.Id);
    }

    /// <summary>A match leaves out what its Map doesn't have and nobody in it uses, though its world has that elsewhere, and so does its ground. Glades would bring all of it into the match.</summary>
    [Fact]
    public void TheGroundHoldsOnlyWhatTheMatchHas()
    {
        EnvironmentRecord world = ShippedDefinitions.Create().EnvironmentOrDefault(TestColonies.ForestWorld).PlayedIn(TestColonies.Mode);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Mode = TestColonies.Mode, Environment = world.Id, Factions = [TestFactions.Clankers, TestFactions.Clankers], MapSize = new Vector2(64f, 64f) };
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions noGlades = new(shipped.Rules, shipped.BotTuning, shipped.Goods, shipped.Units, shipped.Buildings, shipped.Recipes, shipped.Factions,
            [.. shipped.Modes.Select(mode => mode with { Glades = null })], shipped.Environments);
        MatchDefinitions few = noGlades.ReachableBy(settings.Factions, [ShippedGoods.Wood], TestColonies.Mode, world);
        Match match = new(settings, DefinitionOverrides.With(few, ["buildings.sounding_line.KnowHow.Sounder.ChancePercent=100"]), TestMaps.FlatPathfinder(64, 64));
        Assert.Contains(match.Environment.RawResources, raw => !match.Definitions.HasGood(raw.Good));
        EntityId line = match.AddBuilding(SideId.Cyan, _line, new Vector3(-10f, 0f, 9f));
        match.GetBuilding(line).KnowHow.Strikes = 3;

        Assert.NotEmpty(Heard(match, line));
        Assert.All(Heard(match, line), buried => Assert.True(match.Definitions.HasGood(buried.Good)));
    }

    private static EntityId Crewed(Match match)
    {
        EntityId line = match.AddBuilding(SideId.Cyan, _line, new Vector3(-10f, 0f, 9f));
        TestColonies.Crew(match, line);
        return line;
    }

    private static IReadOnlyList<BuriedDeposit> Heard(Match match, EntityId line) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(building => building.Id == line).KnowHow!.Sounding!.Heard;
}
