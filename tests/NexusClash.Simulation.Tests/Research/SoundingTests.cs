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

    private static EntityId Crewed(Match match)
    {
        EntityId line = match.AddBuilding(SideId.Cyan, _line, new Vector3(-10f, 0f, 9f));
        TestColonies.Crew(match, line);
        return line;
    }

    private static IReadOnlyList<BuriedDeposit> Heard(Match match, EntityId line) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(building => building.Id == line).KnowHow!.Sounding!.Heard;
}
