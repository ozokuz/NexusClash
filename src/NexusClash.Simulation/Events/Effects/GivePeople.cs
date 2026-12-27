using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> people come out of the Glade, belong to <paramref name="Whose"/> from now on and walk to its HQ, as Workers of its Faction.
/// <paramref name="AreHurt"/> when they need a bed first, <paramref name="UntilStorm"/> when they are gone as soon as the next Storm begins.</summary>
public sealed record GivePeople(int Count, Whose Whose, bool AreHurt, bool UntilStorm) : EventEffect
{
    internal override EventEffect Broken(int percent) => this with { Count = PartOf(Count, percent) };

    internal override void Apply(IEventHost host, ContestResult result) => host.GivePeople(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1 && System.Enum.IsDefined(Whose) && (!UntilStorm || mode.Weather != null), owner);
}
