using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Crops that grow in a Storm (<see cref="CropRecord"/>): out in the open, all ripe at once, and gone soon after.</summary>
public sealed class StormHarvestTests
{
    private static readonly DefinitionId _field = new("stormweed_field");
    private static readonly DefinitionId _weed = new("stormweed");

    [Fact]
    public void AFieldGrowsOnlyInAStormAndIsRipeWhenThatEnds()
    {
        Match match = TestColonies.Begin();
        EntityId field = match.AddBuilding(SideId.Cyan, _field, new Vector3(18f, 0f, 10f));
        TestResearch.Run(match, 5);
        Assert.Equal(CropStage.Sown, CropOf(match, field)?.Stage);

        match.StageWeather(WeatherPhase.Storm);
        TestResearch.Run(match, 60);
        Assert.Equal(CropStage.Growing, CropOf(match, field)?.Stage);
        Assert.Equal(0, WeedIn(match, field));

        // A match that goes on from here has as good a harvest.
        Match resumed = TestColonies.Begin();
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        foreach (Match each in new[] { match, resumed })
        {
            Assert.True(TestMatches.RunUntil(each, () => !each.IsStormOn, 100f));
            TestMatches.RunTicks(each, 2);
            Assert.Equal((CropStage.Ripe, YieldOf(each)), (CropOf(each, field)?.Stage, WeedIn(each, field)));
            Assert.Null(each.FindGoodsError());
        }
    }

    /// <summary>What nobody brought in rots; what somebody did keeps, and the field comes up again with the next Storm.</summary>
    [Fact]
    public void WhatStaysInTheFieldRotsAndWhatReachedAStoreKeeps()
    {
        Match match = TestColonies.Begin();
        EntityId field = match.AddBuilding(SideId.Cyan, _field, new Vector3(14f, 0f, 4f));
        match.StageWeather(WeatherPhase.Storm, 100f);
        TestResearch.Run(match, 101);
        int grown = WeedIn(match, field);
        Assert.InRange(grown, 1, YieldOf(match) - 1);

        EntityId worker = TestColonies.WorkerBeside(match, field, new Vector3(3f, 0f, 0f));
        Assert.True(TestColonies.Carry(match, [worker], TestColonies.HqOf(match), field, _weed).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => KeptIn(match) > 0, 30f), "Nobody brought any in.");
        TestOrders.Move(match, SideId.Cyan, [worker], new Vector3(-10f, 0f, -10f));
        CropRecord crop = match.Definitions.GetBuilding(_field).KnowHow!.Crop!;
        Assert.True(TestMatches.RunUntil(match, () => WeedIn(match, field) == 0, crop.KeepsSeconds + 5f), "It never rotted.");
        Assert.Equal(CropStage.Rotten, CropOf(match, field)?.Stage);
        TestResearch.Run(match, 20);
        Assert.InRange(KeptIn(match), 1, grown - 1);
        Assert.Null(match.FindGoodsError());

        match.StageWeather(WeatherPhase.Storm, 100f, number: 2);
        TestResearch.Run(match, 101);
        Assert.Equal(grown, WeedIn(match, field));
    }

    [Fact]
    public void NothingGrowsWhereNoStormGetsIn()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        TestPower.Add(match, new DefinitionId("great_dome"), 8.5f, 0.5f);
        TestPower.Add(match, TestPower.Pylon, 5.5f, 0.5f);
        match.GetBuilding(TestPower.Add(match, TestPower.Accumulator, 8.5f, 0.5f)).Power.Charge = 1_000_000;
        EntityId under = match.AddBuilding(SideId.Cyan, _field, new Vector3(8.5f, 0f, 4.5f));
        EntityId outside = match.AddBuilding(SideId.Cyan, _field, new Vector3(8.5f, 0f, 16.5f));
        TestMatches.RunTicks(match, 2);
        match.StageWeather(WeatherPhase.Storm, 60f);
        TestResearch.Run(match, 61);
        Assert.Equal(0, WeedIn(match, under));
        Assert.True(WeedIn(match, outside) > 0);
    }

    /// <summary>Its Breakthrough: fuel from beyond the circle of the HQ, while a Storm is on.</summary>
    [Theory]
    [InlineData(-4f, true, false)]
    [InlineData(4f, false, false)]
    [InlineData(4f, true, true)]
    public void OnlyWhatIsGatheredFarFromTheHqInAStormTeachesIt(float beyondReach, bool isStormOn, bool counts)
    {
        Match match = TestColonies.Begin();
        Vector3 place = match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(match.Mode.Stores!.DepotReach + beyondReach, 0f, 0f);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("coal_station"), place - new Vector3(0f, 0f, 5f));
        match.AddDeposit(new DefinitionId("coal"), place, 100);
        TestOrders.For(match, MatchOrderKind.AssignWorker, [.. Enumerable.Range(0, 4).Select(i => TestColonies.WorkerBeside(match, station, new Vector3(i - 1.5f, 0f, 3f)))], station);
        match.StageWeather(isStormOn ? WeatherPhase.Storm : WeatherPhase.Calm);
        DefinitionId technology = new("storm_harvest");
        Assert.Equal(counts, TestMatches.RunUntil(match, () => TestResearch.NotesOf(match).Broken.Contains(TestResearch.NumberOf(match, technology)), 45f));
        Assert.True(counts || TestResearch.NoteOf(match, technology).Progress == 0);
    }

    private static int YieldOf(Match match) => match.Definitions.GetBuilding(_field).KnowHow!.Crop!.Yield;

    private static int KeptIn(Match match) => TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[_weed];

    private static int WeedIn(Match match, EntityId field) => TestColonies.In(match, field, StoreRole.OutTray)[_weed];

    /// <summary>As a rival sees it, who may come for it.</summary>
    private static CropView? CropOf(Match match, EntityId field) =>
        Observer.Observe(match, Viewer.Of(SideId.Orange)).Buildings.Single(building => building.Id == field).KnowHow?.Crop;
}
