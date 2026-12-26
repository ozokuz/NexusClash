using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The clock of the nearest other open Glade that the winner knows a way into stops for good, without what it would have brought. Whoever held out until then has its answer.</summary>
public sealed record EndDanger : EventEffect
{
    internal override OrderRejection Check(IEventHost host, SideId side) => host.HasRunningDanger(side) ? OrderRejection.None : OrderRejection.NoDangerRuns;

    internal override void Apply(IEventHost host, ContestResult result) => host.EndDanger(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
