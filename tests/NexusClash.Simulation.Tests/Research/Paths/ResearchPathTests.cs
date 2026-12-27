using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Colonies;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Research.Paths;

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

    /// <summary>
    /// The three paths from the first minute to two hours and a half, side by side. A Tier that a colony hasn't earned when the page wants it to is given to it, as how fast one grows is a matter of the economy.
    /// The third Tier's studies ask for Parts, so of those it has as many as its industry pays for; the stages below show them without that.
    /// </summary>
    [Fact]
    public void ThePathsEndAsDifferentColonies()
    {
        Assert.SkipUnless(_only is null or "whole", "Another stage is played.");
        string[] names = ["storm", "fist", "neighbour"];
        Ending[] ends = [.. names.AsParallel().AsOrdered().Select(PlayWhole)];
        foreach (Ending end in ends)
        {
            end.Log.ForEach(output.WriteLine);
        }

        foreach ((string name, Ending end) in names.Zip(ends))
        {
            Assert.Empty(end.Wanted.Except(end.Player.Learned.Select(each => each.Technology.Value)));
            Assert.All(ends.Where(other => other != end), other => Assert.NotEmpty(end.Buildings.Except(other.Buildings)));
        }

        Assert.True(ends[1].Player.FighterCount >= 10 && ends[0].Player.FighterCount == 0 && ends[2].Player.FighterCount == 0, "Only the Long Fist keeps an army.");
    }

    private sealed record Ending(ColonyPlayer Player, string[] Wanted, HashSet<DefinitionId> Buildings, List<string> Log);

    private static Ending PlayWhole(string name)
    {
        ResearchPath path = PathOf(name);
        ColonyPlayer player = new(SideId.Cyan, path.Plan()) { Path = path };
        StagedMatch colony = Colony(path, player).Build();
        List<string> log = [];
        for (int minute = 0; minute < 150; minute += 10)
        {
            int due = Array.FindLastIndex(ResearchPaceTests.TierMinutes, time => time <= minute);
            if (colony.Match.TierStateOf(SideId.Cyan)!.Tier < due)
            {
                colony.Match.StageTier(SideId.Cyan, due);
                log.Add($"{name} is given Tier {due} at {minute}.");
            }

            colony.RunFor(600f, _ => Assert.Null(colony.Match.FindGoodsError()));
        }

        BuildingState[] stands = [.. colony.Match.Buildings.Where(building => building.Side == SideId.Cyan && building is { IsAlive: true, IsUnderConstruction: false })];
        log.Add($"{name} learned {string.Join(", ", player.Learned.Select(each => $"{each.Technology} {MinuteOf(each.Tick):0}"))}.");
        log.Add($"{name} did {string.Join(", ", player.Used.Select(each => $"{each.Key} {each.Value}"))}.");
        log.Add($"{name} ends with {player.FighterCount} fighters, {colony.Match.Fleet!.Carts.Count(cart => cart.Side == SideId.Cyan)} Carts and {string.Join(", ", stands.CountBy(building => building.Definition).Select(each => $"{each.Value} {each.Key}"))}.");
        log.Add($"{name} hall: {player.HallTime}.");
        log.Add($"{name}: {player.State().ReplaceLineEndings(" ")}");
        return new Ending(player, [.. path.OfferedIn(colony.Match, 0), .. path.OfferedIn(colony.Match, 1)], [.. stands.Select(building => building.Definition)], log);
    }

    private static float MinuteOf(long tick) => tick / TickRate.TicksPerSecond / 60f;

    /// <summary>
    /// Each Tier of a path by itself, from the colony it would have by then, until three quarters of an hour after the page's time for the next one; a Capital until two hours and a half. All it wants to
    /// learn there is learned by then.
    /// </summary>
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
        string[] wanted = path.OfferedIn(colony.Match, tier);
        for (int minute = start; minute < end && !wanted.All(id => player.Learned.Any(each => each.Technology.Value == id)); minute += 5)
        {
            colony.RunFor(300f, _ => Assert.Null(colony.Match.FindGoodsError()));
        }

        foreach ((DefinitionId technology, long tick) in player.Learned)
        {
            output.WriteLine($"LEARNED {name} {tier}: {technology} at {start + MinuteOf(tick):0.0}");
        }

        output.WriteLine($"WANTED {name} {tier}: {string.Join(", ", wanted)}");
        output.WriteLine($"HALLTIME {name} {tier}: {player.HallTime}");
        output.WriteLine($"USED {name} {tier}: {string.Join(", ", player.Used.Select(each => $"{each.Key} {each.Value}"))}");
        output.WriteLine($"STATE {player.State().ReplaceLineEndings(" ")} fighters {player.FighterCount}");
        output.WriteLine($"REFUSED {string.Join(", ", player.Refused)}");
        Assert.Empty(wanted.Except(player.Learned.Select(each => each.Technology.Value)));
    }
}
