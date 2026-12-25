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
/// <see cref="Step"/>, which every <see cref="CheckEveryTicks"/> ticks captures a keyframe, restores
/// it into a twin match made from the same settings and then runs the twin beside the match for
/// <see cref="ContinueTicks"/> ticks, giving it the same submitted orders. The twin must hash like the
/// match right after the restore and after every tick it runs, so a keyframe that misses any state a
/// later tick reads fails the scenario that reached it. A scenario that changes the match outside
/// the tick (staging a Unit, dealing damage, cutting the navmesh) ends the twin's run: from there
/// on the twin can't follow, and the next check starts a fresh one.
/// Where Goods lie in stores (ADR 0024), every tick must also leave them all accounted for.
/// </summary>
internal static class ScenarioKeyframes
{
    /// <summary>Match time between two checks: one second.</summary>
    public const int CheckEveryTicks = TickRate.TicksPerSecond;

    /// <summary>How long a twin runs beside the match: several seconds.</summary>
    public const int ContinueTicks = 5 * TickRate.TicksPerSecond;

    private static readonly ConditionalWeakTable<Match, Twin> _twins = new();

    /// <summary>Runs one tick of <paramref name="match"/>, and of its twin while one runs, checking they still hash alike.</summary>
    public static TickResult Step(Match match)
    {
        Twin? twin = _twins.TryGetValue(match, out Twin? running) ? running : null;
        if (twin != null)
        {
            foreach (SubmittedOrder order in match.PendingOrders)
            {
                twin.Match.Submit(order.Issuer, order.Order, order.Tag);
            }

            if (twin.TicksLeft <= 0 || !Follows(twin.Match, match))
            {
                _twins.Remove(match);
                twin = null;
            }
        }

        if (twin == null && match.Tick % CheckEveryTicks == 0)
        {
            twin = new Twin(TwinOf(match), match.Tick, ContinueTicks);
            _twins.AddOrUpdate(match, twin);
        }

        TickResult result = match.Step();
        Assert.True(match.FindGoodsError() is null, $"After tick {result.Tick}: {match.FindGoodsError()}");
        if (twin != null)
        {
            twin.Match.Step();
            twin.TicksLeft--;
            Assert.True(
                match.ComputeStateHash() == twin.Match.ComputeStateHash(),
                $"A match restored from the keyframe taken at tick {twin.KeyframeTick} ran tick {result.Tick} differently.");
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
    private static Match TwinOf(Match match)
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

    /// <summary>A twin match running beside a scenario's match: the tick its keyframe was taken at and how many more ticks it runs.</summary>
    private sealed class Twin(Match match, long keyframeTick, int ticksLeft)
    {
        public Match Match { get; } = match;

        public long KeyframeTick { get; } = keyframeTick;

        public int TicksLeft { get; set; } = ticksLeft;
    }
}
