namespace NexusClash.Simulation.Glades;

/// <summary>How the gate in the Cover of a Glade is. Sent: the numbers stay as they are.</summary>
public enum GladeGate : byte
{
    /// <summary>The Cover has none.</summary>
    None = 0,

    /// <summary>It is as much in the way as the Cover beside it.</summary>
    Shut = 1,

    /// <summary>Everybody gets through, and anybody can shut it.</summary>
    Open = 2,

    /// <summary>It was taken down with the Cover, and nobody shuts it any more.</summary>
    Broken = 3,
}
