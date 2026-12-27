using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial record MatchSettings
{
    private const string GladesKey = "glades";
    private const string GladeDangersKey = "glade_dangers";

    /// <summary>How many Glades the Map has, in a mode that has them. Another mode leaves it alone.</summary>
    public GladeAmount Glades { get; init; } = GladeAmount.Normal;

    /// <summary><see cref="Glades"/> as the match is played: Normal in a mode without them.</summary>
    public GladeAmount PlayedGlades => MatchConfig.FindMode(Mode)?.Glades != null ? Glades : GladeAmount.Normal;

    /// <summary>How dangerous they may be. Another mode leaves it alone.</summary>
    public GladeDangers GladeDangers { get; init; } = GladeDangers.All;

    /// <summary><see cref="GladeDangers"/> as the match is played: All in a mode without them.</summary>
    public GladeDangers PlayedGladeDangers => MatchConfig.FindMode(Mode)?.Glades != null ? GladeDangers : GladeDangers.All;

    internal static void WriteGlades(ConfigFile file, string section, GladeAmount glades, GladeDangers dangers)
    {
        file.SetValue(section, GladesKey, (int)glades);
        file.SetValue(section, GladeDangersKey, (int)dangers);
    }

    internal static GladeAmount ReadGlades(ConfigFile file, string section) =>
        ReadOptional(file, section, GladesKey) is int saved && Enum.IsDefined((GladeAmount)saved) ? (GladeAmount)saved : GladeAmount.Normal;

    internal static GladeDangers ReadGladeDangers(ConfigFile file, string section) =>
        ReadOptional(file, section, GladeDangersKey) is int saved && Enum.IsDefined((GladeDangers)saved) ? (GladeDangers)saved : GladeDangers.All;
}
