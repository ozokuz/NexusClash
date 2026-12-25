using System;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// An amount of Credits, the money of the Market. It is counted in whole <paramref name="Hundredths"/> of a Credit, so that a cheap
/// Good's fee isn't lost to rounding and every machine still gets the same sums. Below zero it is a Debt.
/// </summary>
public readonly record struct Credits(long Hundredths) : IComparable<Credits>
{
    private const long PerCredit = 100;

    /// <summary><paramref name="whole"/> Credits and no hundredths.</summary>
    public static Credits Of(int whole) => new(whole * PerCredit);

    /// <summary>The full Credits in it, rounded down, a Debt too.</summary>
    public long Whole => (Hundredths / PerCredit) - (Hundredths % PerCredit < 0 ? 1 : 0);

    public int CompareTo(Credits other) => Hundredths.CompareTo(other.Hundredths);

    public static Credits operator +(Credits left, Credits right) => new(left.Hundredths + right.Hundredths);

    public static Credits operator -(Credits left, Credits right) => new(left.Hundredths - right.Hundredths);

    public static Credits operator *(Credits each, int times) => new(each.Hundredths * times);

    public static bool operator <(Credits left, Credits right) => left.Hundredths < right.Hundredths;

    public static bool operator >(Credits left, Credits right) => left.Hundredths > right.Hundredths;

    public static bool operator <=(Credits left, Credits right) => left.Hundredths <= right.Hundredths;

    public static bool operator >=(Credits left, Credits right) => left.Hundredths >= right.Hundredths;
}
