using System;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Match;

/// <summary>What there is to learn in the match, for the research screen and the notices.</summary>
public sealed partial class MatchController
{
    /// <summary>Raised when somebody finished a technology or began with one that everybody hears of, or when the viewer's own Team lost what it had studied.</summary>
    public event Action<TickEvent>? ResearchNews;

    /// <summary>The technologies as <paramref name="side"/>'s Faction has them; null in a Match mode without research.</summary>
    public ResearchTree? TreeOf(SideId side) =>
        side == SideId.Neutral || Config == null ? null : Definitions?.RightsOf(Config.FactionOf(side).Id, Config.Mode).Research;
}
