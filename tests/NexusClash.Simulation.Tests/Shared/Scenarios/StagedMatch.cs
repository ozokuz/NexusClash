using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// A match <see cref="ScenarioBuilder"/> staged, with its runner (which does not record a Replay)
/// and the Bots in its Seats. It runs whole ticks through the runner, as the game does.
/// </summary>
internal sealed class StagedMatch(MatchRunner runner, IReadOnlyList<MatchBot> bots)
{
    public MatchRunner Runner { get; } = runner;

    public Match Match => Runner.Match;

    /// <summary>The Bots, in Seat order.</summary>
    public IReadOnlyList<MatchBot> Bots { get; } = bots;

    /// <summary>The Bot in <paramref name="side"/>'s Seat.</summary>
    public MatchBot BotOf(SideId side) => Bots.First(bot => bot.Side == side);

    /// <summary>Runs one tick.</summary>
    public TickResult Step() => Runner.Step();

    /// <summary>Runs <paramref name="seconds"/> of match time, handing each tick's result to <paramref name="onTick"/>.</summary>
    public void RunFor(float seconds, Action<TickResult>? onTick = null) => RunUntil(() => false, seconds, onTick);

    /// <summary>
    /// Runs whole ticks until <paramref name="done"/> holds, the match ends or <paramref name="maxSeconds"/>
    /// pass, handing each tick's result to <paramref name="onTick"/>; true when <paramref name="done"/> held.
    /// </summary>
    public bool RunUntil(Func<bool> done, float maxSeconds, Action<TickResult>? onTick = null)
    {
        ArgumentNullException.ThrowIfNull(done);
        int ticks = (int)(maxSeconds * TickRate.TicksPerSecond);
        for (int i = 0; i < ticks && !done() && !Match.Outcome.IsOver; i++)
        {
            TickResult result = Runner.Step();
            onTick?.Invoke(result);
        }

        return done();
    }
}
