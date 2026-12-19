using System.Numerics;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// Ground-plane vector maths for movement, done as scalar float steps in a fixed order (see
/// <see cref="SimMath"/>) so results never depend on the machine's vector instructions.
/// </summary>
internal static class FlatVectors
{
    public static Vector2 Add(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);

    public static Vector2 Subtract(Vector2 a, Vector2 b) => new(a.X - b.X, a.Y - b.Y);

    public static Vector2 Scale(Vector2 v, float s) => new(v.X * s, v.Y * s);

    public static Vector2 Divide(Vector2 v, float s) => new(v.X / s, v.Y / s);

    public static float Dot(Vector2 a, Vector2 b) => a.X * b.X + a.Y * b.Y;

    /// <summary><paramref name="v"/> scaled to length 1, or zero when it has no length.</summary>
    public static Vector2 Normalized(Vector2 v)
    {
        float lengthSquared = SimMath.LengthSquared(v);
        if (lengthSquared == 0f)
        {
            return v;
        }

        float length = SimMath.Sqrt(lengthSquared);
        return new Vector2(v.X / length, v.Y / length);
    }

    /// <summary><paramref name="v"/> shortened to <paramref name="maxLength"/> when it is longer.</summary>
    public static Vector2 LimitLength(Vector2 v, float maxLength)
    {
        float length = SimMath.Length(v);
        if (length > 0f && maxLength < length)
        {
            v = Divide(v, length);
            v = Scale(v, maxLength);
        }

        return v;
    }
}
