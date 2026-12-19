namespace NexusClash.Systems.Lan;

/// <summary>Why the Guest is gone while the Host keeps hosting, raised with <see cref="LanSession.GuestLeft"/>.</summary>
public enum GuestLeftReason
{
    /// <summary>The Guest chose to leave Match setup.</summary>
    LeftMatchSetup = 0,
    /// <summary>The Guest chose Leave on the result screen.</summary>
    LeftResultScreen = 1,
    /// <summary>The Guest's connection dropped.</summary>
    Disconnected = 2,
}
