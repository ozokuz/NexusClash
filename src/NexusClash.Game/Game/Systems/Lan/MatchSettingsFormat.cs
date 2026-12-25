namespace NexusClash.Systems.Lan;

/// <summary>What written Match settings hold, oldest first. Replays of older builds hold less; everything sent over LAN is <see cref="Current"/>.</summary>
public enum MatchSettingsFormat
{
    /// <summary>From before there were Match modes and Environments.</summary>
    Original,

    /// <summary>They name a Match mode, but no Environment.</summary>
    WithMode,

    /// <summary>They name a Match mode and an Environment, but no Bot characters.</summary>
    WithEnvironment,

    /// <summary>They name a Match mode, an Environment and Bot characters.</summary>
    Current,
}
