using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The <paramref name="Count"/> buildings of <paramref name="Whose"/> nearest the Glade stand still for <paramref name="Seconds"/>, and go on afterwards where they were. HQs never do.</summary>
public sealed record HoldUpBuildings(Whose Whose, int Count, int Seconds) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.HoldUpBuildings(result, Whose, Count, Seconds);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1 && Seconds >= 1 && System.Enum.IsDefined(Whose), owner);
}
