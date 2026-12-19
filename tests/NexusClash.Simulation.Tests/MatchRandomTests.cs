namespace NexusClash.Simulation.Tests;

/// <summary>
/// The match RNG is the match's only gameplay randomness (ADR 0009): the same Map seed gives the
/// same draws on every machine, and its state can be read and restored for keyframes.
/// </summary>
public sealed class MatchRandomTests
{
    [Fact]
    public void ASeedAlwaysGivesTheSameKnownDraws()
    {
        // Recorded from the generator Replays were saved with; changing them breaks old Replays.
        MatchRandom random = new(1234);

        Assert.Equal(0x22C870018F77D2E5UL, random.NextUInt64());
        Assert.Equal(0x62232B03B7E9D306UL, random.NextUInt64());
        Assert.Equal(0.21684594524502665, random.NextDouble());
    }

    [Fact]
    public void NegativeSeedsAreValid()
    {
        MatchRandom random = new(-1);

        Assert.Equal(0xD0B37FC9B3F5B920UL, random.NextUInt64());
    }

    [Fact]
    public void DifferentSeedsGiveDifferentDraws()
    {
        MatchRandom first = new(1);
        MatchRandom second = new(2);

        Assert.NotEqual(first.NextUInt64(), second.NextUInt64());
    }

    [Fact]
    public void RestoringAStateReplaysTheSameDraws()
    {
        MatchRandom random = new(77);
        random.NextUInt64();
        ulong saved = random.State;
        double[] expected = [random.NextDouble(), random.NextDouble(), random.NextDouble()];

        random.NextUInt64();
        random.Restore(saved);

        double[] replayed = [random.NextDouble(), random.NextDouble(), random.NextDouble()];
        Assert.Equal(expected, replayed);
    }

    [Fact]
    public void DoublesStayInTheUnitInterval()
    {
        MatchRandom random = new(5);

        for (int i = 0; i < 10_000; i++)
        {
            double value = random.NextDouble();
            Assert.InRange(value, 0.0, 0.9999999999999999);
        }
    }
}
