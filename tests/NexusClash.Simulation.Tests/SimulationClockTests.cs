namespace NexusClash.Simulation.Tests;

/// <summary>
/// The simulation clock turns frame time into whole simulation ticks: how the time is split into
/// frames never changes how many ticks run, a long frame runs several ticks, and the leftover
/// fraction of a tick is what drawing interpolates by.
/// </summary>
public sealed class SimulationClockTests
{
    [Fact]
    public void ClockRunsATickRateOfTwentyToThirtyHertz()
    {
        Assert.InRange(SimulationClock.TicksPerSecond, 20, 30);
        Assert.Equal(1f / SimulationClock.TicksPerSecond, SimulationClock.TickSeconds, 1e-6f);
    }

    [Fact]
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

        Assert.Equal(SimulationClock.TicksPerSecond, smallTicks);
        Assert.Equal(SimulationClock.TicksPerSecond, oneFrameTicks);
    }

    [Fact]
    public void AFrameShorterThanATickRunsNoTickAndReportsHowFarIntoTheTickItIs()
    {
        SimulationClock clock = new();

        int ticks = clock.Advance(SimulationClock.TickSeconds * 0.25);

        Assert.Equal(0, ticks);
        Assert.Equal(0.25f, clock.InterpolationFraction, 1e-4f);
    }

    [Fact]
    public void SpeedRunsSeveralTicksPerFrame()
    {
        SimulationClock clock = new() { Speed = 8f };

        int ticks = clock.Advance(SimulationClock.TickSeconds);

        Assert.Equal(8, ticks);
    }

    [Fact]
    public void ZeroSpeedOrZeroFrameTimeRunsNoTicks()
    {
        SimulationClock paused = new() { Speed = 0f };
        Assert.Equal(0, paused.Advance(1.0));

        SimulationClock frozen = new();
        Assert.Equal(0, frozen.Advance(0.0));
    }

    [Fact]
    public void AVeryLongFrameIsCappedSoTheGameCanCatchUp()
    {
        SimulationClock clock = new();

        int ticks = clock.Advance(60.0);

        Assert.Equal(SimulationClock.MaxTicksPerFrame, ticks);
        Assert.Equal(0, clock.Advance(0.0));
    }

    [Fact]
    public void TicksConvertToSimulatedSeconds()
    {
        Assert.Equal(2f, SimulationClock.SecondsOf(60), 1e-6f);
        Assert.Equal(0f, SimulationClock.SecondsOf(0));
    }
}
