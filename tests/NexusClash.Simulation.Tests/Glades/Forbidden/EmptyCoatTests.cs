using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Empty Coat, a crew that chooses its own work.</summary>
public sealed class EmptyCoatTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>After a Storm it leaves whoever brought it home for the building with most empty places, and that one runs at full speed with nobody in it.</summary>
    [Fact]
    public void ItGoesWhereMostPeopleAreMissing()
    {
        Match match = TestPerils.Closed("empty_court");
        ((IEventHost)match).HandOutRelic(new ContestResult([new ContestStanding(Cyan, 1, 1)]) { Glade = match.Glades[0] }, new HandOutRelic(Coat(match)));
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        EntityId carrier = TestGlades.Workers(match, Cyan, 1)[0];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [carrier], match.Burdens[0].Id)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Burdens[0].IsThere, 120f), "It never came home.");

        BuildingState theirs = match.GetBuilding(match.AddBuilding(Orange, new("steelworks"), new Vector3(20f, 0f, 24f)));
        EntityId[] crew = [.. Enumerable.Range(0, match.PlacesOf(theirs)).Select(i => match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(20f + i, 0f, 20f)))];
        TestGlades.Crew(match, Orange, theirs.Id, crew);
        float full = match.WorkSpeedOf(theirs);
        Assert.True(TestMatches.Order(match, Orange, MatchOrder.ReleaseCrew(Orange, theirs.Id, [])).Succeeded);
        Assert.Equal(0f, match.WorkSpeedOf(theirs));
        match.StageWeather(WeatherPhase.Storm, 1f);
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 5f));
        Assert.Equal(theirs.Id, match.Burdens[0].To);
        Assert.Equal(full, match.WorkSpeedOf(theirs), 2);
        Assert.Equal(Orange, Assert.Single(TestPerils.Burdens(match)).Side);
    }

    private static ValueList<Simulation.Glades.BurdenRecord> Coat(Match match) =>
        [match.Mode.Glades!.Catalogue.SelectMany(glade => glade.AllEffects).OfType<HandOutRelic>().SelectMany(effect => effect.Relics).First(relic => relic.Id == new DefinitionId("empty_coat"))];
}
