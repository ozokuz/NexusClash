namespace NexusClash.Simulation.Buildings;

/// <summary>A building's quarter turn on the Build grid (ADR 0014). The numeric values travel in orders, over LAN and in Replays.</summary>
public enum BuildRotation : byte
{
    Deg0 = 0,
    Deg90 = 1,
    Deg180 = 2,
    Deg270 = 3,
}

/// <summary>Questions about a <see cref="BuildRotation"/>.</summary>
public static class BuildRotations
{
    /// <summary>True for one of the four quarter turns.</summary>
    public static bool IsDefined(this BuildRotation rotation) => rotation <= BuildRotation.Deg270;

    /// <summary>The next quarter turn, as the placement ghost's rotate key gives it.</summary>
    public static BuildRotation Next(this BuildRotation rotation) => (BuildRotation)(((int)rotation + 1) % 4);

    /// <summary>True when the turn swaps the footprint's width and depth.</summary>
    public static bool IsSideways(this BuildRotation rotation) => rotation is BuildRotation.Deg90 or BuildRotation.Deg270;

    /// <summary>The turn about the vertical axis, in radians.</summary>
    public static float Yaw(this BuildRotation rotation) => (float)((int)rotation * SimMath.Pi * 0.5);

    /// <summary>The quarter turn nearest <paramref name="yaw"/> radians.</summary>
    public static BuildRotation Nearest(float yaw)
    {
        int quarters = (int)SimMath.Floor(yaw / (SimMath.Pi * 0.5) + 0.5);
        return (BuildRotation)(((quarters % 4) + 4) % 4);
    }
}
