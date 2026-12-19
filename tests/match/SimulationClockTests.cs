using GdUnit4;
using NexusClash.Match;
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
    public void ClockRunsATickRateOfTwentyToThirtyHertz()
    {
        AssertThat(SimulationClock.TicksPerSecond).IsBetween(20, 30);
        AssertThat(SimulationClock.TickSeconds).IsEqualApprox(1f / SimulationClock.TicksPerSecond, 1e-6f);
    }

    [TestCase]
    public void OneSecondOfFramesRunsOneSecondOfTicksHoweverItIsSplit()
    {
        SimulationClock smallFrames = new();
        int smallTicks = 0;
        for (int i = 0; i < 144; i++)
            smallTicks += smallFrames.Advance(1.0 / 144.0);

        SimulationClock oneFrame = new();
        int oneFrameTicks = oneFrame.Advance(1.0);

        AssertThat(smallTicks).IsEqual(SimulationClock.TicksPerSecond);
        AssertThat(oneFrameTicks).IsEqual(SimulationClock.TicksPerSecond);
    }

    [TestCase]
    public void AFrameShorterThanATickRunsNoTickAndReportsHowFarIntoTheTickItIs()
    {
        SimulationClock clock = new();

        int ticks = clock.Advance(SimulationClock.TickSeconds * 0.25);

        AssertThat(ticks).IsEqual(0);
        AssertThat(clock.InterpolationFraction).IsEqualApprox(0.25f, 1e-4f);
    }

    [TestCase]
    public void SpeedRunsSeveralTicksPerFrame()
    {
        SimulationClock clock = new() { Speed = 8f };

        int ticks = clock.Advance(SimulationClock.TickSeconds);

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
