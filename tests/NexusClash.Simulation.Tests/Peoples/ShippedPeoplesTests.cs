using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Peoples;

/// <summary>The neutral peoples of Long Combined as they are shipped, on Maps as the generator makes them.</summary>
public sealed class ShippedPeoplesTests
{
    [Fact]
    public void EachOfThemLivesOnSomeMapAndGoesThroughStormsWithBotsAroundIt()
    {
        HashSet<DefinitionId> met = [];
        // Glades leave no room for a third people on the Map of four that seed 6 makes.
        foreach (int seed in new[] { 1, 2, 3, 4, 5, 8 })
        {
            Match match = ScenarioBuilder.OnGeneratedMap(seed, seed > 4 ? MatchFormat.FreeForAllFour : MatchFormat.OneVsOne).InMode(LargeLongMatch.Mode).InWorld(seed % 2 == 0 ? LargeLongMatch.MineralPlanet : LargeLongMatch.Forest).WithEventSeed(seed).WithBots().Build().Match;
            Assert.Equal(3, match.Peoples.Count);
            foreach (PeopleState people in match.Peoples)
            {
                met.Add(people.Event);
                match.StageLiking(people.Id, SideId.Cyan, 4);
            }

            for (int storm = 1; storm <= 2; storm++)
            {
                match.StageWeather(WeatherPhase.Omen, 5f, storm);
                Assert.True(TestMatches.RunUntil(match, () => match.Weather!.Phase == WeatherPhase.Storm, 20f));
                foreach (SideId? seat in new SideId?[] { SideId.Cyan, SideId.Orange, null })
                {
                    Assert.Equal(TestDeals.Seen(match, seat).Peoples, Sent(match, seat).Peoples);
                }

                match.StageWeather(WeatherPhase.Storm, 5f, storm);
                Assert.True(TestMatches.RunUntil(match, () => match.Weather!.Number > storm, 20f));
            }

            Assert.DoesNotContain(TestDeals.Seen(match, null).Peoples.SelectMany(people => people.Likings).SelectMany(liking => liking.Notes), note => note.Reason is LikingReason.AttackedThem);
            Assert.Null(match.FindGoodsError());
        }

        Assert.Equal(ShippedDefinitions.Create().ModeOrDefault(LargeLongMatch.Mode).Events!.Peoples!.Catalogue.Count, met.Count);
    }

    private static MatchView Sent(Match match, SideId? seat)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, TestDeals.Seen(match, seat));
        return MatchViewCodec.Read(new PacketReader(writer.ToArray()));
    }
}
