namespace NexusClash.Simulation.Weather;

/// <summary>Where the match is in its Weather cycle. The numeric values travel over LAN and are kept in Keyframes.</summary>
public enum WeatherPhase : byte
{
    /// <summary>Nothing comes for a while.</summary>
    Calm = 0,

    /// <summary>The next Storm is announced: everybody can see what it brings, and has time to get inside.</summary>
    Omen = 1,

    /// <summary>The Storm is on.</summary>
    Storm = 2,
}
