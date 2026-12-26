using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Colonies;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Colonies in code follow the three example paths of the page with nothing but Orders. The output says when each technology came. <c>RESEARCH_CHANGES</c> plays with other numbers, <c>RESEARCH_SEED</c> on another Map.</summary>
[Trait("Category", "Soak")]
public sealed class ResearchPathTests(ITestOutputHelper output)
{
    private static readonly int _seed = int.Parse(Environment.GetEnvironmentVariable("RESEARCH_SEED") ?? "1");

    /// <summary><c>ONLY_PATH</c> plays one stage, such as <c>storm 2</c>.</summary>
    private static readonly string? _only = Environment.GetEnvironmentVariable("ONLY_PATH");

    private static ResearchPath PathOf(string name) => name switch { "storm" => ResearchPath.StormEaters, "fist" => ResearchPath.LongFist, _ => ResearchPath.GoodNeighbour };

    private static ScenarioBuilder Colony(ResearchPath path, ColonyPlayer player) => ScenarioBuilder.OnGeneratedMap(_seed).WithChangedDefinitions(ResearchPlay.Changed)
        .WithMapSettings(TestMapSettings.Standard(MapShape.Square, 96, 96) with { ElevationLevels = 0, ObstacleDensity = 15 })
        .InMode(LargeLongMatch.Mode).InWorld(new DefinitionId("forest_world")).WithFactions(path.Faction, new DefinitionId(path.Faction.Value == "elarans" ? "clankers" : "elarans"))
        .WithoutFogOfWar().WithDriver(() => player);

    /// <summary>The three paths from the first minute to two hours and a half, side by side.</summary>
    [Fact]
    public void ThePathsEndAsDifferentColonies()
    {
        Assert.SkipUnless(_only is null or "whole", "Another stage is played.");
        string[] names = ["storm", "fist", "neighbour"];
        (ColonyPlayer Player, StagedMatch Colony, List<string> Log)[] runs = [.. names.AsParallel().AsOrdered().Select(name =>
        {
            ResearchPath path = PathOf(name);
            ColonyPlayer player = new(SideId.Cyan, path.Plan()) { Path = path };
            StagedMatch colony = Colony(path, player).Build();
            List<string> log = [];
            for (int minute = 10; minute <= 150; minute += 10)
            {
                int due = Array.FindLastIndex(ResearchPaceTests.TierMinutes, time => time <= minute - 10);
                if (colony.Match.TierStateOf(SideId.Cyan)!.Tier < due)
                {
                    colony.Match.StageTier(SideId.Cyan, due);
                    log.Add($"HELPED {name}: Tier {due} at {minute - 10}");
                }

                colony.RunFor(600f, _ => Assert.Null(colony.Match.FindGoodsError()));
                log.Add($"AT {name} {minute}: {player.State().ReplaceLineEndings(" ")}");
            }

            return (player, colony, log);
        })];
        foreach ((string name, (ColonyPlayer player, StagedMatch colony, List<string> log)) in names.Zip(runs))
        {
            log.ForEach(output.WriteLine);
            output.WriteLine($"TIERS {name}: {string.Join(", ", player.Reached.Select(each => $"{each.Tier} at {each.Tick / TickRate.TicksPerSecond / 60f:0.0} ({each.Waited})"))}");
            output.WriteLine($"LEARNED {name}: {string.Join(", ", player.Learned.Select(each => $"{each.Technology} {each.Tick / TickRate.TicksPerSecond / 60f:0.0}"))}");
            output.WriteLine($"HALLTIME {name}: {player.HallTime}");
            output.WriteLine($"USED {name}: {string.Join(", ", player.Used.Select(each => $"{each.Key} {each.Value}"))}");
            output.WriteLine($"END {name}: {player.FighterCount} fighters, {colony.Match.Fleet!.Carts.Count(cart => cart.Side == SideId.Cyan)} Carts, {string.Join(", ", colony.Match.Buildings.Where(building => building.Side == SideId.Cyan).CountBy(building => building.Definition).Select(each => $"{each.Key} {each.Value}"))}");
        }
    }

    /// <summary>Each Tier of a path by itself, from the colony it would have by then, until the time the page has for the next one; a Capital until two hours and a half.</summary>
    [Theory]
    [InlineData("storm", 0)]
    [InlineData("storm", 1)]
    [InlineData("storm", 2)]
    [InlineData("storm", 3)]
    [InlineData("fist", 0)]
    [InlineData("fist", 1)]
    [InlineData("fist", 2)]
    [InlineData("fist", 3)]
    [InlineData("neighbour", 0)]
    [InlineData("neighbour", 1)]
    [InlineData("neighbour", 2)]
    [InlineData("neighbour", 3)]
    public void APathLearnsWhatItsTierOffers(string name, int tier)
    {
        Assert.SkipUnless(_only == null || _only == $"{name} {tier}", "Another stage is played.");
        ResearchPath path = PathOf(name);
        ColonyPlayer player = new(SideId.Cyan, path.Plan()) { Path = path };
        ScenarioBuilder builder = Colony(path, player);
        if (tier > 0)
        {
            builder.WithStep(match =>
            {
                player.Stage(match, tier);
                player.StageLearned(match, tier);
            });
        }

        StagedMatch colony = builder.Build();
        int start = ResearchPaceTests.TierMinutes[tier];
        int end = tier < 3 ? ResearchPaceTests.TierMinutes[tier + 1] + 45 : 150;
        string[] wanted = path.Technologies[tier];
        for (int minute = start; minute < end && !wanted.All(id => player.Learned.Any(each => each.Technology.Value == id)); minute += 5)
        {
            colony.RunFor(300f, _ => Assert.Null(colony.Match.FindGoodsError()));
            output.WriteLine($"AT {minute + 5}: {player.State().ReplaceLineEndings(" ")}");
        }

        foreach ((DefinitionId technology, long tick) in player.Learned)
        {
            output.WriteLine($"LEARNED {name} {tier}: {technology} at {start + (tick / TickRate.TicksPerSecond / 60f):0.0}");
        }

        output.WriteLine($"HALLS {string.Join("; ", colony.Match.Buildings.Where(building => building.Side == SideId.Cyan && building.Definition.Value is "study_hall" or "observatory" or "testing_range").Select(hall => $"{hall.Definition} site {hall.IsUnderConstruction} bigger {hall.Works.IsBigger} planned {hall.Works.Planned} crew {colony.Match.UnitsInside.Count(unit => unit.Inside == hall.Id)} {string.Join("<", colony.Match.WhyStopped(hall)?.Steps.Select(step => $"{step.Kind} {step.Good}") ?? [])}"))}");
        output.WriteLine($"HALLTIME {name} {tier}: {player.HallTime}");
        output.WriteLine($"POWER {string.Join("; ", colony.Match.Buildings.Where(building => building.Side == SideId.Cyan && building.Definition.Value is "hq" or "elaran_hq" or "study_hall" or "generator" or "pylon").Select(each => $"{each.Definition}{(each.IsUnderConstruction ? " SITE" : "")}{(each.Conditions.IsBroken ? " BROKEN" : "")} {each.Position.X:0},{each.Position.Z:0}"))}");
        output.WriteLine($"USED {name} {tier}: {string.Join(", ", player.Used.Select(each => $"{each.Key} {each.Value}"))}");
        output.WriteLine($"STATE {player.State().ReplaceLineEndings(" ")} fighters {player.FighterCount}");
        output.WriteLine($"REFUSED {string.Join(", ", player.Refused)}");
        Assert.Empty(wanted.Except(player.Learned.Select(each => each.Technology.Value)));
    }
}
