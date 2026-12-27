using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The winner's buildings in the Glade work at <paramref name="PerMille"/> thousandths of their speed until the Glade is over.</summary>
public sealed record HurryBuildings(int PerMille) : EventEffect
{
    /// <summary>The answer itself is what counts (Match.LaterClock.cs).</summary>
    internal override void Apply(IEventHost host, ContestResult result)
    {
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && PerMille > 1000, owner);
}
