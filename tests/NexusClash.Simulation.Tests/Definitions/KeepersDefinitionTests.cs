using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>A match refuses neighbours, prices and one-strike weapons that can't work.</summary>
public sealed class KeepersDefinitionTests
{
    private static readonly MatchDefinitions _valid = TestKeepers.AddTo(TestMatches.Definitions());

    [Fact]
    public void WhatCannotWorkIsRefused()
    {
        AssertRefused(rule => rule with { Fitting = [.. rule.Fitting, new(TestKeepers.Den, TestKeepers.Press)] });
        AssertRefused(rule => rule with { Fitting = [new(TestKeepers.Den, new DefinitionId("nothing"))] });
        AssertRefused(rule => rule with { MostCounted = 0 });
        AssertRefused(TestKeepers.Den, den => den with { Arrivals = den.Arrivals! with { Price = new(new GoodAmount(new("nothing"), 4), 0.5f, 0f) } });
        AssertRefused(TestKeepers.Den, den => den with { Arrivals = den.Arrivals! with { Price = new(new GoodAmount(TestKeepers.Honey, 4), 1.5f, 0f) } });
        AssertRefused(TestKeepers.Press, press => press with { StationGood = null });
        Assert.Throws<ArgumentException>(() => _valid.With(units:
        [
            .. _valid.Units.Select(unit => unit.Id == TestMatches.CombatRobot ? unit with { Weapon = unit.Weapon! with { KillsUser = true } } : unit),
        ]));
    }

    private static void AssertRefused(Func<NeighboursRecord, NeighboursRecord> change) =>
        Assert.Throws<ArgumentException>(() => _valid.With(factions:
        [
            .. _valid.Factions.Select(faction => faction.Neighbours is { } rule ? faction with { Neighbours = change(rule) } : faction),
        ]));

    private static void AssertRefused(DefinitionId building, Func<BuildingRecord, BuildingRecord> change) =>
        Assert.Throws<ArgumentException>(() => _valid.With(buildings: [.. _valid.Buildings.Select(record => record.Id == building ? change(record) : record)]));
}
