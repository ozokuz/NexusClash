using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>Whom a Storm of wrecks costs a building: every player, or nobody (ADR 0054). How often that is in real matches <see cref="WreckLossTests"/> measures.</summary>
public sealed class EvenLossTests
{
    private const int Storms = 40;
    private static readonly ComingDepositsRecord _rules = TestWrecks.Rules with { PerStorm = 4, FirstPercent = 10, LastPercent = 85, NearHq = 14f, FarFromHq = 26f, ClearOfHq = 9f };

    [Fact]
    public void InAStormEverybodyLosesABuildingOfAboutTheSameWorthOrNobodyDoes()
    {
        Match match = Begin();
        foreach ((SideId side, float x) in new[] { (SideId.Cyan, 1f), (SideId.Orange, -1f) })
        {
            // A cheap one and a dear one for each, and Cyan, whose colony is larger, would be hit more often.
            match.AddBuilding(side, TestColonies.Depot, new Vector3(-8f * x, 0f, 6f));
            match.AddBuilding(side, TestColonies.Sawmill, new Vector3(-8f * x, 0f, -6f));
        }

        match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-20f, 0f, 14f));
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-20f, 0f, -14f));

        BuildingState[][] hits = [.. Enumerable.Range(1, Storms).Select(number => HitBy(match, number))];

        Assert.Contains(hits, hit => hit.Length > 0);
        Assert.Contains(hits, hit => hit.Length == 0);
        Assert.All(hits.Where(hit => hit.Length > 0), hit =>
        {
            Assert.Equal([SideId.Cyan, SideId.Orange], hit.Select(building => building.Side).Order());
            Assert.Single(hit.Select(building => building.Definition).Distinct());
        });
    }

    [Fact]
    public void WhereOnePlayerHasNothingToLoseNobodyLosesAnything()
    {
        Match match = Begin();
        foreach (float z in new[] { -14f, -6f, 6f, 14f })
        {
            match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, z));
        }

        Assert.All(Enumerable.Range(1, Storms), number => Assert.Empty(HitBy(match, number)));
        Assert.NotEmpty(match.ComingDeposits);
    }

    /// <summary>The rings are laid a while before anybody hears of them, and who builds there then can't know.</summary>
    [Fact]
    public void WhatWasBuiltBeforeAnybodyCouldKnowIsSpared()
    {
        Match match = Begin();
        match.StageWeather(WeatherPhase.Calm, 1f);
        match.Step();
        ComingDeposit coming = match.ComingDeposits[0];
        Assert.False(match.KnowsComing(SideId.Cyan, coming));
        EntityId unwarned = match.AddBuilding(SideId.Cyan, TestColonies.Depot, coming.Place);

        match.StageWeather(WeatherPhase.Omen, 1f);
        DepositCame came = TestWrecks.RunToLanding(match, 60f);

        Assert.Equal(coming.Place, came.Position);
        Assert.True(came.Deposit.IsNone);
        Assert.Equal(match.GetBuilding(unwarned).MaxHp, match.GetBuilding(unwarned).Hp);
    }

    private static Match Begin()
    {
        Match match = TestWrecks.Begin(_rules);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(20f, 0f, 0f));
        return match;
    }

    /// <summary>The buildings under the rings of Storm <paramref name="number"/>.</summary>
    private static BuildingState[] HitBy(Match match, int number)
    {
        match.StageWeather(WeatherPhase.Omen, number: number);
        match.Step();
        Vector2 ring = TestWrecks.Wreck.Footprint;
        return [.. match.Buildings.Where(building => match.ComingDeposits.Any(coming => PlacementPreview.FootprintsOverlap(coming.Place, ring.X * 0.5f, ring.Y * 0.5f, building.Position, building.Footprint)))];
    }
}
