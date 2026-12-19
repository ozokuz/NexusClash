namespace NexusClash.Simulation.Tests;

/// <summary>
/// The simulation advances in fixed ticks of a known length, so a tick count always stands for the
/// same simulated time.
/// </summary>
public sealed class TickRateTests
{
    [Fact]
    public void TheSimulationTicksAtTwentyToThirtyHertz()
    {
        Assert.InRange(TickRate.TicksPerSecond, 20, 30);
        Assert.Equal(1f / TickRate.TicksPerSecond, TickRate.TickSeconds, 1e-6f);
    }

    [Fact]
    public void TicksConvertToSimulatedSeconds()
    {
        Assert.Equal(2f, TickRate.SecondsOf(2 * TickRate.TicksPerSecond), 1e-6f);
        Assert.Equal(0f, TickRate.SecondsOf(0));
    }

}
