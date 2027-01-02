using System;
using System.Runtime.CompilerServices;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Keyframes checked inside every scenario (story 8): the scenario helpers step the match through
/// <see cref="Step"/>, which captures a keyframe at a whole second, restores
/// it into a twin match made from the same settings and then runs the twin beside the match for
/// <see cref="ContinueTicks"/> ticks, giving it the same submitted orders. The twin must hash like the
/// match right after the restore and after every tick it runs, so a keyframe that misses any state a
/// later tick reads fails the scenario that reached it. A scenario that changes the match outside
/// the tick (staging a Unit, dealing damage, cutting the navmesh) ends the twin's run: from there
/// on the twin can't follow, and the next check starts a fresh one.
/// A twin makes a tick cost several times as much, so after one that ran to its end the match goes on
/// alone for <see cref="RestTicks"/>, or until the next order: only long waits are checked in part.
/// Where Goods lie in stores (ADR 0024), every tick must also leave them all accounted for.
/// </summary>
internal static class ScenarioKeyframes
{
    /// <summary>A check starts only at a whole second of match time.</summary>
    public const int CheckEveryTicks = TickRate.TicksPerSecond;

    /// <summary>How long a twin runs beside the match: several seconds.</summary>
    public const int ContinueTicks = 5 * TickRate.TicksPerSecond;

    /// <summary>How long a match goes on alone after a twin has followed it to the end of its run.</summary>
    public const int RestTicks = 15 * TickRate.TicksPerSecond;

    private static readonly ConditionalWeakTable<Match, Watch> _watches = new();

    /// <summary>Runs one tick of <paramref name="match"/>, and of its twin while one runs, checking they still hash alike.</summary>
    public static TickResult Step(Match match)
    {
        Watch watch = _watches.GetOrCreateValue(match);
        if (match.PendingOrders.Count > 0)
        {
            watch.RestsUntil = 0;
        }

        if (watch.Twin != null)
        {
            foreach (SubmittedOrder order in match.PendingOrders)
            {
                watch.Twin.Submit(order.Issuer, order.Order, order.Tag);
            }

            if (!Follows(watch.Twin, match))
            {
                watch.Twin = null;
            }
        }

        if (watch.Twin == null && match.Tick >= watch.RestsUntil && match.Tick % CheckEveryTicks == 0)
        {
            watch.Twin = TwinOf(match);
            watch.KeyframeTick = match.Tick;
        }

        TickResult result = match.Step();
        Assert.True(match.FindGoodsError() is null, $"After tick {result.Tick}: {match.FindGoodsError()}");
        if (watch.Twin != null)
        {
            watch.Twin.Step();
            Assert.True(
                match.ComputeStateHash() == watch.Twin.ComputeStateHash(),
                $"A match restored from the keyframe taken at tick {watch.KeyframeTick} ran tick {result.Tick} differently.");
            if (match.Tick - watch.KeyframeTick >= ContinueTicks)
            {
                watch.Twin = null;
                watch.RestsUntil = match.Tick + RestTicks;
            }
        }

        return result;
    }

    /// <summary>True while nothing outside the tick changed <paramref name="match"/> since <paramref name="twin"/> last matched it.</summary>
    private static bool Follows(Match twin, Match match) =>
        match.ComputeStateHash() == twin.ComputeStateHash()
        && match.Pathfinder.NavigationVersion == twin.Pathfinder.NavigationVersion
        && match.Pathfinder.Footprints.Count == twin.Pathfinder.Footprints.Count;

    /// <summary>
    /// A twin of <paramref name="match"/>: a match made from the same settings and definitions with
    /// the keyframe captured now restored into it.
    /// </summary>
    public static Match TwinOf(Match match)
    {
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        DotRecastPathfinder pathfinder = match.Map is { } map
            ? TestMaps.Pathfinder(map.Terrain)
            : TestMaps.FlatPathfinder((int)MathF.Ceiling(match.Settings.MapSize.X), (int)MathF.Ceiling(match.Settings.MapSize.Y));
        Match twin = new(match.Settings, match.Definitions, pathfinder);
        twin.RestoreKeyframe(keyframe);
        Assert.True(
            match.ComputeStateHash() == twin.ComputeStateHash(),
            $"A match restored from the keyframe taken at tick {match.Tick} hashes differently.");
        return twin;
    }

    /// <summary>What is known of a scenario's match: the twin that runs beside it, the tick of its keyframe, and until when none does.</summary>
    private sealed class Watch
    {
        public Match? Twin { get; set; }

        public long KeyframeTick { get; set; }

        public long RestsUntil { get; set; }
    }
}
