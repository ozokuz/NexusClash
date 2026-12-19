using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The simulation clock turns frame time into whole simulation ticks: how the time is split into
/// frames never changes how many ticks run, a long frame runs several ticks, and the leftover
/// fraction of a tick is what drawing interpolates by.
/// </summary>
[TestSuite]
public sealed class SimulationClockTests
{
    [TestCase]
    public void OneSecondOfFramesRunsOneSecondOfTicksHoweverItIsSplit()
    {
        SimulationClock smallFrames = new();
        int smallTicks = 0;
        for (int i = 0; i < 144; i++)
        {
            smallTicks += smallFrames.Advance(1.0 / 144.0);
        }

        SimulationClock oneFrame = new();
        int oneFrameTicks = oneFrame.Advance(1.0);

        AssertThat(smallTicks).IsEqual(TickRate.TicksPerSecond);
        AssertThat(oneFrameTicks).IsEqual(TickRate.TicksPerSecond);
    }

    [TestCase]
    public void AFrameShorterThanATickRunsNoTickAndReportsHowFarIntoTheTickItIs()
    {
        SimulationClock clock = new();

        int ticks = clock.Advance(TickRate.TickSeconds * 0.25);

        AssertThat(ticks).IsEqual(0);
        AssertThat(clock.InterpolationFraction).IsEqualApprox(0.25f, 1e-4f);
    }

    [TestCase]
    public void SpeedRunsSeveralTicksPerFrame()
    {
        SimulationClock clock = new() { Speed = 8f };

        int ticks = clock.Advance(TickRate.TickSeconds);

        AssertThat(ticks).IsEqual(8);
    }

    [TestCase]
    public void ZeroSpeedOrZeroFrameTimeRunsNoTicks()
    {
        SimulationClock paused = new() { Speed = 0f };
        AssertThat(paused.Advance(1.0)).IsEqual(0);

        SimulationClock frozen = new();
        AssertThat(frozen.Advance(0.0)).IsEqual(0);
    }

    [TestCase]
    public void AVeryLongFrameIsCappedSoTheGameCanCatchUp()
    {
        SimulationClock clock = new();

        int ticks = clock.Advance(60.0);

        AssertThat(ticks).IsEqual(SimulationClock.MaxTicksPerFrame);
        AssertThat(clock.Advance(0.0)).IsEqual(0);
    }
}
