using System.Diagnostics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

public sealed class TownKeyframeTests(ITestOutputHelper output)
{
    /// <summary>Two towns with loads on the way, Carts on the road, fires burning, Robots on pads and tired crews go on from a Keyframe as if nothing had happened.</summary>
    [Fact]
    public void ATownGoesOnTheSameFromAKeyframe()
    {
        StagedMatch town = RunningColony.Town(LargeLongMatch.Forest).Build();
        town.RunFor(5.5f * 60f);
        long start = Stopwatch.GetTimestamp();
        SimulationKeyframe keyframe = town.Match.CaptureKeyframe();
        double capture = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        start = Stopwatch.GetTimestamp();
        StagedMatch twin = town.RestoredTwin(keyframe);
        output.WriteLine($"{keyframe.StateLength / 1024.0:0} KiB, captured in {capture:0.0} ms and restored in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.0} ms with the pathfinder");

        for (int second = 0; second < 60; second++)
        {
            town.RunFor(1f);
            twin.RunFor(1f);
            Assert.Equal(town.Match.ComputeStateHash(), twin.Match.ComputeStateHash());
        }
    }
}
