using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>The modifiers of a world on what ships. That Thin Ground stays fair is in <see cref="MapGeneration.ShippedEnvironmentTests"/>.</summary>
public sealed class WorldModifierTests
{
    private static readonly DefinitionId _long = new("long_combined");

    [Fact]
    public void OnlyWhatDoesSomethingInAWorldIsOffered()
    {
        MatchDefinitions all = ShippedDefinitions.Create();
        foreach (EnvironmentRecord world in all.Environments)
        {
            foreach (MatchModeRecord mode in all.Modes)
            {
                WorldModifier[] offered = Offered(all, world, mode);
                Assert.Contains(new WorldModifier(WorldModifierKind.ThinGround), offered);
                Assert.Equal((world.PlayedIn(mode.Id).Weather ?? mode.Weather) != null, offered.Any(modifier => modifier.Kind == WorldModifierKind.BorrowedStorm));
                Assert.Equal(mode.Economy?.Traders != null || mode.Events?.Peoples != null, offered.Any(modifier => modifier.Kind == WorldModifierKind.NoMansWorld));

                // Nothing falls on a world without the rule that lets it, and nobody borrows what they have.
                Assert.DoesNotContain(offered, modifier => modifier.Of?.Value == "breaker_fields" || modifier.Of == world.Id);
                foreach (WorldModifier modifier in offered)
                {
                    EnvironmentRecord played = WorldModifiers.Apply(world, [modifier], mode, all.Goods, all.Environments, seed: 5);
                    Assert.True(played.PlayedIn(mode.Id) with { Modes = [] } != world.PlayedIn(mode.Id) with { Modes = [] } || WorldModifiers.Apply(mode, [modifier]) != mode, $"{modifier} does nothing on {world.Id} in {mode.Id}");
                    _ = new MatchDefinitions(all.Rules, all.BotTuning, all.Goods, all.Units, all.Buildings, all.Recipes, all.Factions, all.Modes, [.. all.Environments.Select(each => each.Id == world.Id ? played : each)]);
                }
            }
        }
    }

    [Fact]
    public void ABorrowedStormLeavesTheGroundItsOwnClock()
    {
        MatchDefinitions all = ShippedDefinitions.Create();
        MatchModeRecord mode = all.ModeOrDefault(_long);
        EnvironmentRecord cinder = all.EnvironmentOrDefault(new DefinitionId("cinder_reach"));
        EnvironmentRecord played = WorldModifiers.Apply(cinder, [new WorldModifier(WorldModifierKind.BorrowedStorm, new DefinitionId("mineral_planet"))], mode, all.Goods, all.Environments, seed: 5);

        // The lava still takes turns of two and the flare those of three.
        Assert.Equal(6, played.Storm!.Round);
        for (int storm = 1; storm <= 6; storm++)
        {
            string[] expected = [storm % 2 == 1 ? "lava_middle" : "lava_outer", storm % 3 == 0 ? "dust" : "flare"];
            Assert.Equal(expected, played.Storm.OfNumber(storm).Hazards.Select(hazard => hazard.Id.Value));
        }

        Assert.Contains(played.Covers, kind => kind.Id.Value == "shade");
    }

    [Fact]
    public void ASilentOmenHasOneOfThreeStormsAndSaysWhichOnlyOnceItBreaks()
    {
        MatchDefinitions all = ShippedDefinitions.Create();
        EnvironmentRecord world = all.EnvironmentOrDefault(TestColonies.ForestWorld);
        MatchModeRecord mode = all.ModeOrDefault(_long);
        EnvironmentRecord played = WorldModifiers.Apply(world, [new WorldModifier(WorldModifierKind.SilentOmen)], mode, all.Goods, all.Environments, seed: 5);
        string[][] storms = [.. Enumerable.Range(1, 24).Select(number => played.Storm!.OfNumber(number).Hazards.Select(hazard => hazard.Id.Value).ToArray())];
        string[] own = [.. world.Storm!.Hazards.Select(hazard => hazard.Id.Value)];
        Assert.InRange(storms.Count(storm => storm.Intersect(own).Any()), 1, 23);
        Assert.All(storms, storm => Assert.True(storm.Length > 0 && (storm.Intersect(own).Count() is 0 || storm.Except(own).Count() is 0)));

        Match match = TestColonies.BeginWith(definitions => definitions.With(environments: [.. definitions.Environments.Select(each => each.Id == world.Id ? played : each)]));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 10f);
        Assert.Equal((0, null), (Seen(match, SideId.Cyan).KnownNumber, Seen(match, SideId.Cyan).WindYaw));
        Assert.Equal(1, Seen(match, null).KnownNumber);
        match.StageWeather(WeatherPhase.Storm);
        Assert.Equal(1, Seen(match, SideId.Cyan).KnownNumber);
    }

    private static WeatherView Seen(Match match, SideId? viewer) => TestDeals.Seen(match, viewer).Weather!;

    private static WorldModifier[] Offered(MatchDefinitions all, EnvironmentRecord world, MatchModeRecord mode) => [.. WorldModifiers.OfferedIn(world, mode, all.Goods, all.Environments)];
}
