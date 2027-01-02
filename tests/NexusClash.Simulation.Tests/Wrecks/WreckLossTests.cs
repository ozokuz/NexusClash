using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>
/// How often a player loses a building to a wreck, in matches between Bots: a measurement for tuning, as <see cref="EvenLossTests"/> checks the rule. Two counts: what really fell in the match, and, for many more Storms, what the rings of
/// Storms would lie on that came to a copy of the same colonies. It runs only where <c>WRECK_SEEDS</c> says how many matches of each Format to play.
/// </summary>
[Trait("Category", "Soak")]
public sealed class WreckLossTests(ITestOutputHelper output)
{
    private const int StormsTried = 40;
    private static readonly DefinitionId _world = new("breaker_fields");
    private static readonly int[] _looksAt = [330, 640, 940, 1240, 1540];
    private static readonly MatchFormat[] _formats = [MatchFormat.OneVsOne, MatchFormat.FreeForAllThree, MatchFormat.TwoVsTwo];

    /// <param name="Hit">How many buildings of each Side lay under rings of one Storm.</param>
    private sealed record Storm(MatchFormat Format, int Seed, int Second, int Number, bool IsReal, int[] Hit);

    public static bool IsAskedFor => Environment.GetEnvironmentVariable("WRECK_SEEDS") != null;

    [Fact(Skip = "A measurement. Set WRECK_SEEDS, such as to 8, to take it.", SkipUnless = nameof(IsAskedFor))]
    public void HowOftenAPlayerLosesABuilding()
    {
        int seeds = int.Parse(Environment.GetEnvironmentVariable("WRECK_SEEDS")!, CultureInfo.InvariantCulture);
        (MatchFormat Format, int Seed)[] runs = [.. from format in _formats from seed in Enumerable.Range(1, seeds) select (format, seed)];
        Storm[] storms = [.. ParallelWork.Run(runs, run => Play(run.Format, run.Seed)).SelectMany(each => each)];
        foreach (bool isReal in new[] { false, true })
        {
            foreach (MatchFormat format in _formats)
            {
                Report($"{(isReal ? "fell" : "laid")} {format}", [.. storms.Where(storm => storm.IsReal == isReal && storm.Format == format)]);
            }

            Report(isReal ? "fell, all" : "laid, all", [.. storms.Where(storm => storm.IsReal == isReal)]);
        }
    }

    private void Report(string what, Storm[] storms)
    {
        int players = storms.Sum(storm => storm.Hit.Length);
        int hit = storms.Sum(storm => storm.Hit.Count(count => count > 0));
        int some = storms.Count(storm => storm.Hit.Any(count => count > 0));
        int uneven = storms.Count(storm => storm.Hit.Distinct().Count() > 1);
        output.WriteLine($"#{what}: {storms.Length} Storms, {players} times a player; lost one or more {hit} ({100.0 * hit / Math.Max(1, players):0.00} %), {storms.Sum(storm => storm.Hit.Sum())} buildings; Storms with a loss {some}, uneven {uneven}");
    }

    private static List<Storm> Play(MatchFormat format, int seed)
    {
        SideId[] sides = [.. MatchFormats.Sides(format)];
        DefinitionId[] all = [.. ShippedDefinitions.Factions().Select(shipped => shipped.Faction.Id)];
        DefinitionId[] factions = [.. sides.Select((_, seat) => all[((seed * 3) + seat) % all.Length])];
        MatchRunner runner = BotMatches.Create(seed * 7919, format, environment: _world, mode: TestColonies.Mode, factions: factions);
        Match match = runner.Match;
        List<Storm> storms = [];
        int looks = 0;
        int[]? fell = null;
        while (match.Tick < 1650 * TickRate.TicksPerSecond && !match.Outcome.IsOver)
        {
            if (looks < _looksAt.Length && match.Tick >= _looksAt[looks] * TickRate.TicksPerSecond)
            {
                looks++;
                if (match.Weather!.Phase == WeatherPhase.Calm)
                {
                    storms.AddRange(Look(ScenarioKeyframes.TwinOf(match), format, seed, sides));
                }
            }

            int number = match.Weather!.Number;
            ComingDeposit[] coming = [.. match.ComingDeposits];
            (EntityId Id, SideId Side)[][] under = coming.Length == 0 ? [] : [.. coming.Select(each => Under(match, each))];
            if (match.Weather.Phase == WeatherPhase.Storm)
            {
                fell ??= new int[sides.Length];
            }

            foreach (DepositCame came in runner.Step().Events.OfType<DepositCame>())
            {
                int which = Array.FindIndex(coming, each => each.Place == came.Position);
                foreach ((EntityId id, SideId side) in which < 0 ? [] : under[which])
                {
                    fell![Array.IndexOf(sides, side)] += match.TryGetBuilding(id, out BuildingState? standing) && standing.IsAlive ? 0 : 1;
                }
            }

            if (fell != null && match.Weather.Phase != WeatherPhase.Storm)
            {
                storms.Add(new Storm(format, seed, (int)(match.Tick / TickRate.TicksPerSecond), number, IsReal: true, [.. sides.Where(side => !match.IsOutOfPlay(side)).Select(side => fell[Array.IndexOf(sides, side)])]));
                fell = null;
            }
        }

        return storms;
    }

    private static IEnumerable<Storm> Look(Match copy, MatchFormat format, int seed, SideId[] sides)
    {
        int second = (int)(copy.Tick / TickRate.TicksPerSecond);
        int first = copy.Weather!.Number + 1;
        for (int number = first; number < first + StormsTried; number++)
        {
            copy.StageWeather(WeatherPhase.Omen, number: number);
            copy.Step();
            (EntityId Id, SideId Side)[] under = [.. copy.ComingDeposits.Where(coming => coming.Storm == number).SelectMany(coming => Under(copy, coming)).Distinct()];
            yield return new Storm(format, seed, second, number, IsReal: false, [.. sides.Where(side => !copy.IsOutOfPlay(side)).Select(side => under.Count(hit => hit.Side == side))]);
        }
    }

    private static (EntityId Id, SideId Side)[] Under(Match match, ComingDeposit coming)
    {
        System.Numerics.Vector2 ring = match.FillOf(coming.Kind).Footprint;
        return [.. match.Buildings.Where(building => building.IsAlive && building.Side != SideId.Neutral
            && PlacementPreview.FootprintsOverlap(coming.Place, ring.X * 0.5f, ring.Y * 0.5f, building.Position, building.Footprint)).Select(building => (building.Id, building.Side))];
    }
}
