using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Wildlife;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Ceilings;

/// <summary>A world under the ground, on its own Maps: a Quake brings the ceiling down where the Omen showed it and nothing holds it.</summary>
public sealed class HollowBelowTests(ITestOutputHelper output)
{
    private static readonly DefinitionId _world = new("hollow_below");
    private static readonly DefinitionId _prop = new("prop");
    private static readonly DefinitionId _farm = new("farm");
    private static readonly DefinitionId _lamp = new("work_lamp");

    [Fact]
    public void AQuakeBringsDownOnlyWhatTheOmenShowedAndNobodyProppedUp()
    {
        Match match = WildlifeMapTests.Begin(_world, MatchFormat.OneVsOne, 7919);
        match.StageWeather(WeatherPhase.Omen, 2f);
        match.Step();
        ComingDeposit[] shown = [.. match.ComingDeposits];
        int cells = match.Cover!.CellsX * match.Cover.CellsZ;
        int loose = Enumerable.Range(0, cells).Count(cell => match.Cover.ShareAt(new("held_ceiling"), cell, TeamId.Neutral) < CoverMap.Full);
        int rock = match.Deposits.Count(deposit => deposit.Fill != null) * 9;
        output.WriteLine($"{shown.Length} falls; rock {rock * 100 / cells}%, loose {loose * 100 / cells}% of the Map; {string.Join(", ", match.Deposits.GroupBy(each => each.Fill?.Id.Value ?? each.Good.Value).Select(each => $"{each.Key} {each.Count()}"))}");
        Assert.True(shown.Length >= 4);
        Assert.All(shown, each => Assert.False(match.IsCeilingHeld(each.Place)));

        match.AddBuilding(SideId.Cyan, _prop, shown[0].Place + new Vector3(2.5f, 0f, 0f));
        match.Step();
        Assert.DoesNotContain(match.ComingDeposits, each => each.Id == shown[0].Id);

        Dictionary<EntityId, int> before = match.Buildings.ToDictionary(building => building.Id, building => building.Hp);
        List<DepositCame> came = [];
        while (match.Weather!.Phase != WeatherPhase.Calm)
        {
            came.AddRange(match.Step().Events.OfType<DepositCame>());
        }

        Assert.NotEmpty(came);
        Assert.All(came, each => Assert.Contains(shown.Skip(1), ring => Vector3.Distance(ring.Place, each.Position) < 1f));
        Assert.All(match.Buildings, building => Assert.True(building.Hp >= before[building.Id]));
    }

    [Fact]
    public void AFarmWorksOnlyInTheLightOfALampThatHasPower()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, world: _world);
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        EntityId nearHome = TestPower.Add(match, _farm, hq.X, hq.Z + 12f);
        EntityId farOff = TestPower.Add(match, _farm, 40f, 30f);
        TestPower.Add(match, _lamp, 35f, 30f);
        TestMatches.RunTicks(match, 2);
        Assert.False(match.HasItsLight(match.GetBuilding(nearHome)));

        TestPower.Add(match, _lamp, hq.X + 4f, hq.Z + 5f);
        TestMatches.RunTicks(match, 2);

        // The HQ feeds the lamp beside it. Nothing feeds the other one, which still makes its ground good to build a farm on.
        Assert.True(match.HasItsLight(match.GetBuilding(nearHome)));
        Assert.False(match.HasItsLight(match.GetBuilding(farOff)));
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(farOff)));
    }

    [Fact]
    public void SporesSlowTheLivingOutsideOnceTheQuakeIsOver()
    {
        Match match = TestColonies.Begin(world: _world);
        UnitState worker = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(30f, 0f, 20f)));
        match.StageWeather(WeatherPhase.Storm);
        match.Step();
        Assert.Equal((1f, worker.MaxHp), (match.StormPaceOf(worker), worker.Hp));

        match.StageWeather(WeatherPhase.Storm, 20f);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.Equal(0.5f, match.StormPaceOf(worker));
        Assert.True(worker.Hp < worker.MaxHp);
    }
}
