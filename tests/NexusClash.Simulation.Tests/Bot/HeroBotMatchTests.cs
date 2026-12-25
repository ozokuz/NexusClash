using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches in which Bots play every Hero, in the Soak category: every match must finish,
/// and every ability the Bot can cast must be used in some match. The test output lists how often.
/// </summary>
[Trait("Category", "Soak")]
public sealed class HeroBotMatchTests
{
    private const int MaxMinutes = 60;

    private static readonly int[] _seeds = [4242, 7, 31, 12, 101, 202];

    private sealed record Played(int Seed, long Seconds, bool IsOver, List<DefinitionId> Heroes, List<DefinitionId> Casts, int Deaths);

    [Fact]
    public void BotsBuildReviveAndCastWithEveryHeroAndTheirMatchesFinish()
    {
        DefinitionId[][] pairs = [[TestFactions.Clankers, TestFactions.Clankers], [ShippedElarans.Id, ShippedElarans.Id], [TestFactions.Clankers, ShippedElarans.Id], [ShippedSnaggletooths.Id, TestFactions.Clankers], [ShippedElarans.Id, ShippedSnaggletooths.Id], [ShippedGorrakai.Id, ShippedGorrakai.Id], [ShippedCinderhoard.Id, TestFactions.Clankers], [ShippedCinderhoard.Id, ShippedCinderhoard.Id], [ShippedCombhold.Id, ShippedCombhold.Id], [ShippedBlackquill.Id, TestFactions.Clankers], [ShippedBlackquill.Id, ShippedBlackquill.Id]];
        (int Seed, DefinitionId[] Factions)[] runs = [.. pairs.SelectMany(pair => _seeds.Select(seed => (seed, pair)))];

        Played[] played = ParallelWork.Run(runs, run => Play(run.Seed, run.Factions));

        ITestOutputHelper? output = TestContext.Current.TestOutputHelper;
        foreach (Played match in played)
        {
            output?.WriteLine($"seed {match.Seed}: {match.Seconds} s, over: {match.IsOver}, Heroes {string.Join(", ", match.Heroes)}, {match.Deaths} deaths, {match.Casts.Count} casts");
        }

        foreach (IGrouping<DefinitionId, DefinitionId> ability in played.SelectMany(match => match.Casts).GroupBy(cast => cast).OrderBy(group => group.Key.Value))
        {
            output?.WriteLine($"{ability.Key}: {ability.Count()}");
        }

        Assert.All(played, match => Assert.True(match.IsOver, $"Seed {match.Seed} didn't finish."));
        UnitRecord[] all = [.. ShippedDefinitions.Create().Units.Where(unit => unit.Hero != null)];
        Assert.Equal(all.Select(hero => hero.Id).ToHashSet(), played.SelectMany(match => match.Heroes).ToHashSet());
        string[] castable = [.. all
            .SelectMany(unit => unit.Hero!.Abilities).Where(ability => ability.Kind != AbilityKind.Passive).Select(ability => ability.Id.Value)];
        Assert.Empty(castable.Except(played.SelectMany(match => match.Casts).Select(cast => cast.Value)));
    }

    private static Played Play(int seed, DefinitionId[] factions)
    {
        MatchRunner runner = BotMatches.Create(seed, factions: factions);
        Match match = runner.Match;
        List<DefinitionId> heroes = [];
        List<DefinitionId> casts = [];
        Dictionary<SideId, bool> alive = [];
        int deaths = 0;
        for (int tick = 0; tick < MaxMinutes * 60 * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            casts.AddRange(runner.Step().Events.OfType<AbilityCast>().Select(cast => cast.Ability));
            foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
            {
                bool isAlive = match.HeroOf(side).IsAlive;
                deaths += alive.GetValueOrDefault(side) && !isAlive ? 1 : 0;
                alive[side] = isAlive;
                if (isAlive && match.TryGetUnit(match.HeroOf(side).Unit, out UnitState hero) && !heroes.Contains(hero.HeroDefinition))
                {
                    heroes.Add(hero.HeroDefinition);
                }
            }
        }

        return new Played(seed, match.Tick / TickRate.TicksPerSecond, match.Outcome.IsOver, heroes, casts, deaths);
    }
}
