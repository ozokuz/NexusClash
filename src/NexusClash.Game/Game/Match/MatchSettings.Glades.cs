using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial record MatchSettings
{
    private const string GladesKey = "glades";

    /// <summary>How many Glades the Map has, in a mode that has them. Another mode leaves it alone.</summary>
    public GladeAmount Glades { get; init; } = GladeAmount.Normal;

    /// <summary><see cref="Glades"/> as the match is played: Normal in a mode without them.</summary>
    public GladeAmount PlayedGlades => MatchConfig.FindMode(Mode)?.Glades != null ? Glades : GladeAmount.Normal;

    internal static void WriteGlades(ConfigFile file, string section, GladeAmount glades) => file.SetValue(section, GladesKey, (int)glades);

    internal static GladeAmount ReadGlades(ConfigFile file, string section) =>
        ReadOptional(file, section, GladesKey) is int saved && Enum.IsDefined((GladeAmount)saved) ? (GladeAmount)saved : GladeAmount.Normal;
}
