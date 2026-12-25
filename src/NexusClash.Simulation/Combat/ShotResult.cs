namespace NexusClash.Simulation.Combat;

/// <summary>What became of a shot.</summary>
public enum ShotResult
{
    Hit = 0,

    /// <summary>Fired up a Cliff, it went wide.</summary>
    Missed = 1,

    /// <summary>The target's shield stopped it.</summary>
    Blocked = 2,

    /// <summary>One that bursts landed off its mark, where it hurt whoever was near.</summary>
    Scattered = 3,
}
