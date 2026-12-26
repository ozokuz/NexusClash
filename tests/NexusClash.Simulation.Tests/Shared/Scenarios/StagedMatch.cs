using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// A match <see cref="ScenarioBuilder"/> staged, with its runner (which does not record a Replay)
/// and the Bots in its Seats. It runs whole ticks through the runner, as the game does.
/// </summary>
internal sealed class StagedMatch(MatchRunner runner, IReadOnlyList<MatchBot> bots, IReadOnlyList<Func<IOrderSource>> drivers)
{
    public MatchRunner Runner { get; } = runner;

    public Match Match => Runner.Match;

    /// <summary>The Bots, in Seat order.</summary>
    public IReadOnlyList<MatchBot> Bots { get; } = bots;

    /// <summary>The Bot in <paramref name="side"/>'s Seat.</summary>
    public MatchBot BotOf(SideId side) => Bots.First(bot => bot.Side == side);

    /// <summary>
    /// A twin of this match: a match made from the same settings and definitions with <paramref name="keyframe"/>, by default
    /// one captured now, restored into it, and fresh Bots and drivers in the same Seats. A Bot's state is not match
    /// state, so the twin of a match with Bots follows it only when taken before the first tick, while every Bot
    /// is still fresh; the keyframe then carries the staging, its queued orders included. Drivers have to remember nothing for a later one.
    /// </summary>
    public StagedMatch RestoredTwin(SimulationKeyframe? keyframe = null)
    {
        if (Match.Tick != 0 && Bots.Count > 0)
        {
            throw new InvalidOperationException("A twin with fresh Bots follows the match only from before its first tick.");
        }

        keyframe ??= Match.CaptureKeyframe();
        Match twin = new(Match.Settings, Match.Definitions, PathfinderFor(Match.Settings));
        twin.RestoreKeyframe(keyframe);
        List<MatchBot> bots = [.. Bots.Select(bot => new MatchBot(bot.Side))];
        return new StagedMatch(new MatchRunner(twin, [.. drivers.Select(driver => driver()), .. bots], record: false), bots, drivers);
    }

    /// <summary>A pathfinder of its own on the generated Map of <paramref name="settings"/>, or on flat ground of their size without one.</summary>
    public static DotRecastPathfinder PathfinderFor(MatchStartSettings settings) => settings.Map is GeneratedMap map
        ? TestMaps.Pathfinder(map.Terrain)
        : TestMaps.FlatPathfinder((int)settings.MapSize.X, (int)settings.MapSize.Y);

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
