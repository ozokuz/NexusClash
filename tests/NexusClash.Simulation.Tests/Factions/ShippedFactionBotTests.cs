using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>
/// A short match of every shipped Faction (<see cref="ShippedDefinitions.Factions"/>) against itself in every
/// Environment, a Bot in both Seats. Whole matches are Soak tests of their own.
/// </summary>
public sealed class ShippedFactionBotTests
{
    private const int MapSeed = 4242;

    /// <summary>The longest a Bot may go without finishing another building of its opening.</summary>
    private const int MaxSecondsPerStep = 90;

    [Fact]
    public void EveryFactionsBotCompletesItsOpeningWithoutARefusedOrStuckStep()
    {
        (DefinitionId Faction, DefinitionId Environment)[] openings =
        [
            .. ShippedDefinitions.Create().Environments.SelectMany(world => ShippedDefinitions.Factions().Select(shipped => (shipped.Faction.Id, world.Id))),
        ];

        string[][] problems = ParallelWork.Run(openings, opening => PlayOpening(opening.Faction, opening.Environment));

        Assert.Empty(problems.SelectMany(each => each));
    }

    /// <summary>Plays until every building of the opening stands on both Sides; returns what went wrong.</summary>
    private static string[] PlayOpening(DefinitionId faction, DefinitionId environment)
    {
        MatchRunner runner = BotMatches.Create(MapSeed, environment: environment, factions: [faction, faction]);
        Match match = runner.Match;
        MatchBot[] bots = [.. runner.Sources.OfType<MatchBot>()];
        IReadOnlyList<DefinitionId> opening = match.FactionOf(SideId.Cyan).BotPlan.Opening;
        List<string> problems = [];
        int[] built = new int[bots.Length];
        long lastStep = 0;
        while (built.Any(count => count < opening.Count))
        {
            foreach (OrderOutcome refused in runner.Step().Outcomes.Where(outcome => outcome is { Kind: MatchOrderKind.PlaceBuilding or MatchOrderKind.Build, Succeeded: false }))
            {
                problems.Add($"{faction} in {environment}: {refused.Kind} was refused at {Seconds(match.Tick)} s: {refused.Rejection}.");
            }

            for (int i = 0; i < bots.Length; i++)
            {
                int standing = opening.Count(step => match.Buildings.Any(b => b.Side == bots[i].Side && b.IsOperational && b.Definition == step));
                if (standing > built[i])
                {
                    built[i] = standing;
                    lastStep = match.Tick;
                }
            }

            if (Seconds(match.Tick - lastStep) > MaxSecondsPerStep)
            {
                problems.Add($"{faction} in {environment}: stuck at {Seconds(match.Tick)} s with {string.Join(" and ", built)} of {opening.Count} opening buildings.");
                break;
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"{faction} in {environment}: opening done after {Seconds(match.Tick)} s.");
        return [.. problems];
    }

    private static long Seconds(long ticks) => ticks / TickRate.TicksPerSecond;
}
