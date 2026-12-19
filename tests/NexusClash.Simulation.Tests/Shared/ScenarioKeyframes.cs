using System;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Keyframes checked inside every scenario (story 8): the scenario helpers step the match through
/// <see cref="Step"/>, which every <see cref="CheckEveryTicks"/> ticks captures a keyframe, restores
/// it into a twin match made from the same settings and runs the twin through the same tick. The
/// twin must hash like the match right after the restore and again after the tick, so a keyframe that
/// misses any state the next tick reads fails the scenario that reached it.
/// </summary>
internal static class ScenarioKeyframes
{
    /// <summary>Match time between two checks: one second.</summary>
    public const int CheckEveryTicks = TickRate.TicksPerSecond;

    /// <summary>Runs one tick of <paramref name="match"/>, checking a keyframe taken before it when one is due.</summary>
    public static TickResult Step(Match match)
    {
        Match? twin = match.Tick % CheckEveryTicks == 0 ? TwinOf(match) : null;
        TickResult result = match.Step();
        if (twin != null)
        {
            twin.Step();
            Assert.True(
                match.ComputeStateHash() == twin.ComputeStateHash(),
                $"A match restored from the keyframe taken before tick {result.Tick} ran that tick differently.");
        }

        return result;
    }

    /// <summary>
    /// A twin of <paramref name="match"/>: a match made from the same settings and definitions with
    /// the keyframe captured now restored into it.
    /// </summary>
    private static Match TwinOf(Match match)
    {
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        MapTerrain terrain = match.Map?.Terrain
            ?? MapTerrain.CreateFlat((int)MathF.Ceiling(match.Settings.MapSize.X), (int)MathF.Ceiling(match.Settings.MapSize.Y));
        Match twin = new(match.Settings, match.Definitions, new DotRecastPathfinder(terrain));
        twin.RestoreKeyframe(keyframe);
        Assert.True(
            match.ComputeStateHash() == twin.ComputeStateHash(),
            $"A match restored from the keyframe taken at tick {match.Tick} hashes differently.");
        return twin;
    }
}
