using System;
using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>That a Keyframe keeps everything a match goes on with.</summary>
internal static class TestKeyframes
{
    /// <summary>Checks that <paramref name="match"/> goes on from here by <paramref name="play"/> just as a copy that a Keyframe taken now is restored to.</summary>
    /// <param name="create">Makes a match with the same settings and definitions.</param>
    /// <returns>The copy, played on.</returns>
    public static Match AssertPlaysOn(Match match, Func<Match> create, Action<Match> play)
    {
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match restored = create();
        restored.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, restored.ComputeStateHash());
        Assert.Equal(TestDeals.Seen(match, null) with { Epoch = 0 }, TestDeals.Seen(restored, null) with { Epoch = 0 });
        play(match);
        play(restored);

        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
        return restored;
    }
}
