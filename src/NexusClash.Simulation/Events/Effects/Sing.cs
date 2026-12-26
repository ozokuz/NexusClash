using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Everybody with ears who is in the Glade or within <paramref name="Cells"/> cells of it sleeps for <paramref name="Seconds"/>, and buildings there stand still. Each time it reaches <paramref name="Grows"/> cells further, until that is <paramref name="Most"/> cells more.
/// Those with a battery hear nothing, and it spares whoever gave the answer when <paramref name="SparesWinner"/>.</summary>
public sealed record Sing(int Seconds, int Cells, int Grows, int Most, bool SparesWinner) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.Sing(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && Seconds >= 1 && Cells >= 0 && Grows >= 0 && Most >= 0, owner);
}
