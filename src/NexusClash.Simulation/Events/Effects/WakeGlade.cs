using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Such a noise that the clock of the nearest Glade with <paramref name="Danger"/> begins, opened or not, if it hasn't yet. Nothing happens where there is none.</summary>
public sealed record WakeGlade(GladeDanger Danger) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.WakeGlade(result, Danger);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
