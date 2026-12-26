using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The Answering Well: it calls Workers who are out of nobody's sight.</summary>
public sealed class AnsweringWellTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>A Worker of the nearest base walks there and stays until its player orders it home, or the well is closed.</summary>
    [Fact]
    public void ItCallsAWorkerUntilItIsClosed()
    {
        Match match = TestPerils.Opened("answering_well");
        EntityId called = default;
        Assert.True(TestMatches.RunUntil(match, () => (called = Called(match)) != default, 61f));
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(called).Position, TestGlades.Middle) < 4f, 60f));
        TestMatches.Order(match, match.GetUnit(called).Side, MatchOrder.ForUnits(MatchOrderKind.Move, match.GetUnit(called).Side, [called], default) with { Point = new Vector3(-10f, 0f, 0f) });
        Assert.Equal(default, Called(match));

        Assert.True(TestMatches.RunUntil(match, () => Called(match) != default, 61f));
        TestPerils.Begin(match, "close", 3, new("stone"), 10);
        TestPerils.WaitForAnswer(match, "close", 60f);
        TestMatches.RunTicks(match, 65 * TickRate.TicksPerSecond);
        Assert.Equal(default, Called(match));
    }

    /// <summary>What is sent down comes up as something else, and leaves the other answers open.</summary>
    [Fact]
    public void WhatGoesDownComesUpRaw()
    {
        Match match = TestPerils.Opened("answering_well");
        (EntityId camp, _) = TestPerils.Begin(match, "send_planks", 1, new("planks"), 10);
        TestPerils.WaitForAnswer(match, "send_planks", 20f);
        Assert.True(TestColonies.In(match, camp, StoreRole.OutTray)[ShippedGoods.Wood] > 0);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, new("send_metal")));
        Assert.Null(match.FindGoodsError());
    }

    private static EntityId Called(Match match) => match.Units.FirstOrDefault(unit => match.GladeErrandOf(unit.Id) is { Kind: Simulation.Glades.GladeErrandKind.Called })?.Id ?? default;
}
