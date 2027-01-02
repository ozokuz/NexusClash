using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.TimedGround;

/// <summary>Bots and ground that closes: their Orders leave everybody the time to come back.</summary>
public sealed class BotTideTests
{
    /// <summary>A Bot whose Workers all gather in the mud, and whose fighters cross it, loses nobody's load or health to a tide, and its Workers are back in the mud once it is out.</summary>
    [Theory]
    [InlineData("gorrakai")]
    [InlineData("blackquill")]
    public void NobodyOfABotIsCaughtByTheTide(string faction)
    {
        DefinitionId id = new(faction);
        MatchRunner runner = BotMatches.Create(4242, environment: new DefinitionId("drowned_moor"), mode: new DefinitionId("short_combat"), factions: [id, id]);
        Match match = runner.Match;
        List<UnitsWashedAshore> washed = [];
        int inTheMud = 0;
        while (match.ClosedGround == 0 && match.Tick < 300 * TickRate.TicksPerSecond)
        {
            inTheMud = SimMath.Max(inTheMud, WorkersInTheMud(match));
            washed.AddRange(runner.Step().Events.OfType<UnitsWashedAshore>());
        }

        Assert.NotEqual(0, match.ClosedGround);
        Assert.NotEqual(0, inTheMud);
        Assert.Empty(washed);
        while (match.ClosedGround != 0)
        {
            runner.Step();
        }

        for (int i = 0; i < 20 * TickRate.TicksPerSecond && WorkersInTheMud(match) == 0; i++)
        {
            runner.Step();
        }

        Assert.NotEqual(0, WorkersInTheMud(match));
    }

    private static int WorkersInTheMud(Match match) =>
        match.Units.Count(unit => unit is { IsAlive: true, Gathering: not null } && unit.Side != SideId.Neutral && match.Map!.Terrain.MarkAt(unit.Position) != 0);
}
