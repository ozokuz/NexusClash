using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Worker of <paramref name="Whose"/> that is nearest walks to the middle of the Glade and stays there, until somebody orders it away or an <see cref="EndRepeats"/> lets it go.</summary>
public sealed record CallWorker(Whose Whose) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.CallWorker(result, Whose);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && System.Enum.IsDefined(Whose), owner);
}
