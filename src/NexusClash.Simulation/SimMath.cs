using System;
using System.Numerics;

namespace NexusClash.Simulation;

/// <summary>
/// The one place gameplay maths goes through. Simulation code calls these instead of
/// <see cref="Math"/> or <see cref="MathF"/> directly, so a platform-dependent function can be
/// swapped for a deterministic one here if results ever drift between machines. Add functions as
/// simulation code needs them.
/// </summary>
/// <remarks>
/// The vector functions work component by component in a fixed order, as scalar float maths,
/// rather than through <see cref="Vector3"/>'s hardware-accelerated members, whose rounding may
/// differ between machines.
/// </remarks>
public static class SimMath
{
    /// <summary>The ratio of a circle's circumference to its diameter.</summary>
    public const double Pi = Math.PI;

    /// <summary>One metre level with the ground at <paramref name="angle"/> radians, from +X towards +Z.</summary>
    public static Vector3 Direction(double angle) => new((float)Cos(angle), 0f, (float)Sin(angle));

    /// <summary>The largest integer less than or equal to <paramref name="value"/>.</summary>
    public static double Floor(double value) => Math.Floor(value);

    /// <summary>The smallest integer greater than or equal to <paramref name="value"/>.</summary>
    public static double Ceiling(double value) => Math.Ceiling(value);

    /// <summary><paramref name="value"/> rounded to the nearest integer, halves to even.</summary>
    public static double Round(double value) => Math.Round(value);

    /// <summary><paramref name="value"/> rounded to the nearest integer, halves as <paramref name="mode"/> says.</summary>
    public static double Round(double value, MidpointRounding mode) => Math.Round(value, mode);

    /// <summary>The square root of <paramref name="value"/>.</summary>
    public static double Sqrt(double value) => Math.Sqrt(value);

    /// <summary>The square root of <paramref name="value"/>, in float precision.</summary>
    public static float Sqrt(float value) => MathF.Sqrt(value);

    /// <summary>The largest whole number whose square is at most <paramref name="value"/>, exact for every value from 0.</summary>
    public static long WholeSqrt(long value)
    {
        long root = (long)Math.Sqrt(value);
        while (root > 0 && root > value / root)
        {
            root--;
        }

        while (root + 1 <= value / (root + 1))
        {
            root++;
        }

        return root;
    }

    /// <summary>e raised to <paramref name="power"/>.</summary>
    public static double Exp(double power) => Math.Exp(power);

    /// <summary><paramref name="value"/> raised to <paramref name="power"/>.</summary>
    public static double Pow(double value, double power) => Math.Pow(value, power);

    /// <summary>The cosine of <paramref name="radians"/>.</summary>
    public static double Cos(double radians) => Math.Cos(radians);

    /// <summary>The sine of <paramref name="radians"/>.</summary>
    public static double Sin(double radians) => Math.Sin(radians);

    /// <summary>The angle in radians whose tangent is <paramref name="y"/> / <paramref name="x"/>.</summary>
    public static double Atan2(double y, double x) => Math.Atan2(y, x);

    /// <summary>The larger of two values.</summary>
    public static double Max(double first, double second) => Math.Max(first, second);

    /// <summary>The larger of two values.</summary>
    public static float Max(float first, float second) => Math.Max(first, second);

    /// <summary>The larger of two values.</summary>
    public static long Max(long first, long second) => Math.Max(first, second);

    /// <summary>The larger of two values.</summary>
    public static int Max(int first, int second) => Math.Max(first, second);

    /// <summary>The smaller of two values.</summary>
    public static double Min(double first, double second) => Math.Min(first, second);

    /// <summary>The smaller of two values.</summary>
    public static float Min(float first, float second) => Math.Min(first, second);

    /// <summary>The smaller of two values.</summary>
    public static long Min(long first, long second) => Math.Min(first, second);

    /// <summary>The smaller of two values.</summary>
    public static int Min(int first, int second) => Math.Min(first, second);

    /// <summary>The absolute value.</summary>
    public static double Abs(double value) => Math.Abs(value);

    /// <summary>The absolute value.</summary>
    public static float Abs(float value) => Math.Abs(value);

    /// <summary>The absolute value.</summary>
    public static int Abs(int value) => Math.Abs(value);
    public static int Sign(int value) => Math.Sign(value);

    /// <summary><paramref name="value"/> kept within <paramref name="min"/> and <paramref name="max"/>.</summary>
    public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);

    /// <summary><paramref name="value"/> kept within <paramref name="min"/> and <paramref name="max"/>.</summary>
    public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);

    /// <summary><paramref name="value"/> kept within <paramref name="min"/> and <paramref name="max"/>.</summary>
    public static long Clamp(long value, long min, long max) => Math.Clamp(value, min, max);

    /// <summary>The squared length of <paramref name="value"/>: X² + Y², summed in that order.</summary>
    public static float LengthSquared(Vector2 value) => value.X * value.X + value.Y * value.Y;

    /// <summary>The length of <paramref name="value"/>.</summary>
    public static float Length(Vector2 value) => MathF.Sqrt(LengthSquared(value));

    /// <summary>The squared length of <paramref name="value"/>: X² + Y² + Z², summed in that order.</summary>
    public static float LengthSquared(Vector3 value) => value.X * value.X + value.Y * value.Y + value.Z * value.Z;

    /// <summary>The length of <paramref name="value"/>.</summary>
    public static float Length(Vector3 value) => MathF.Sqrt(LengthSquared(value));

    /// <summary>The squared distance between <paramref name="from"/> and <paramref name="to"/>.</summary>
    public static float DistanceSquared(Vector3 from, Vector3 to) => LengthSquared(to - from);

    /// <summary><paramref name="value"/> scaled to length 1, or zero when it has no length.</summary>
    public static Vector3 Normalize(Vector3 value)
    {
        float lengthSquared = LengthSquared(value);
        if (lengthSquared == 0f)
        {
            return Vector3.Zero;
        }

        float length = MathF.Sqrt(lengthSquared);
        return new Vector3(value.X / length, value.Y / length, value.Z / length);
    }
}
