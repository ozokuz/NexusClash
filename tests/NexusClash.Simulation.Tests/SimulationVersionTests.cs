using System.Globalization;
using System.Linq;

namespace NexusClash.Simulation.Tests;

/// <summary>
/// Every bump of <see cref="SimulationVersion.Current"/> adds one line to its ledger, so two
/// branches bumping to the same number conflict when merged.
/// </summary>
public sealed class SimulationVersionTests
{
    [Fact]
    public void TheBumpLedgerCountsUpOneAtATimeToTheCurrentVersion()
    {
        int[] numbers = SimulationVersion.Bumps
            .Select(bump => int.Parse(bump[..bump.IndexOf(':')], CultureInfo.InvariantCulture))
            .ToArray();

        Assert.NotEmpty(numbers);
        Assert.Equal(SimulationVersion.Current, numbers[^1]);
        Assert.All(numbers.Zip(numbers.Skip(1)), pair => Assert.Equal(pair.First + 1, pair.Second));
    }

    [Fact]
    public void EveryBumpSaysWhatChanged()
    {
        Assert.All(SimulationVersion.Bumps, bump =>
        {
            int colon = bump.IndexOf(':');
            Assert.True(colon > 0, $"'{bump}' must read 'number: what changed'");
            Assert.False(string.IsNullOrWhiteSpace(bump[(colon + 1)..]), $"'{bump}' says nothing changed");
        });
    }
}
