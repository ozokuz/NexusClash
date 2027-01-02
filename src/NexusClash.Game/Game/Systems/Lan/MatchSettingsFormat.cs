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

    /// <summary>They have the Bot characters too, but no settings that only some modes have.</summary>
    WithCharacters,

    /// <summary>They have what the Host changed about the economy, but don't say whether there are Schemes, Patents and shocks.</summary>
    WithEconomy,

    /// <summary>They say that too, but nothing about Map events.</summary>
    WithCardSwitches,

    /// <summary>They say how Map events come, but not how many Glades there are.</summary>
    WithMapEvents,

    /// <summary>They say that too, but not whether neutral peoples live on the Map.</summary>
    WithGlades,

    /// <summary>They say that too, but not which kinds of Map event come or how dangerous Glades may be.</summary>
    WithPeoples,

    /// <summary>They say that too, but not what is changed about the world.</summary>
    WithKinds,

    /// <summary>They have everything.</summary>
    Current,
}
