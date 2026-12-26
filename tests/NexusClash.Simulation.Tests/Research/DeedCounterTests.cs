using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Research;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The ways to count a deed that no shipped technology needs yet, as those to come will use them.</summary>
public sealed class DeedCounterTests
{
    /// <summary>"Ten different Workers in one minute": one that comes twice is one, and one that came too long ago is none.</summary>
    [Fact]
    public void DifferentOnesWithinATimeHaveToBeCloseTogether()
    {
        DeedCounter counter = new(new DeedRecord(DeedKind.BringLoad, 3) { Tally = DeedTally.Different, Span = DeedSpan.Within, Seconds = 60 });
        CountAt(counter, second: 0, what: 1);
        CountAt(counter, second: 30, what: 2);
        CountAt(counter, second: 50, what: 2);
        Assert.Equal(2, counter.Progress);

        CountAt(counter, second: 60, what: 3);
        Assert.Equal((2, false), (counter.Progress, counter.IsDone));
        CountAt(counter, second: 61, what: 1);
        Assert.True(counter.IsDone);
    }

    /// <summary>"One crew for ten minutes": each building has a clock of its own, which a second without starts anew.</summary>
    [Fact]
    public void WhatIsHeldByOneStartsAnewWhenItEnds()
    {
        DeedCounter counter = new(new DeedRecord(DeedKind.KeepCrew) { Span = DeedSpan.Held, Seconds = 5, IsOfOne = true });
        for (int second = 0; second < 8; second++)
        {
            CountAt(counter, second, of: second < 4 ? 1 : 2);
            counter.EndSecond(second * TickRate.TicksPerSecond);
        }

        Assert.Equal((4, false), (counter.Progress, counter.IsDone));
        CountAt(counter, second: 8, of: 2);
        Assert.True(counter.IsDone);
    }

    /// <summary>"Hold one place against two attacks": hit after hit is one attack, and two places with one each aren't enough.</summary>
    [Fact]
    public void WhatHasToBeApartCountsOnceUntilItWasLeftInPeace()
    {
        DeedCounter counter = new(new DeedRecord(DeedKind.HoldFarPlace, 2) { IsOfOne = true, SecondsApart = 60 });
        CountAt(counter, second: 0, of: 1);
        CountAt(counter, second: 50, of: 1);
        CountAt(counter, second: 100, of: 1);
        CountAt(counter, second: 100, of: 2);
        Assert.Equal(1, counter.Progress);

        CountAt(counter, second: 160, of: 1);
        Assert.True(counter.IsDone);
    }

    private static void CountAt(DeedCounter counter, int second, int of = 0, int what = 0) => counter.Count(second * TickRate.TicksPerSecond, 1, of, what);
}
