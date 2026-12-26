using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Opens the closed Ramp for everybody, once the work is done. From then on every building on the High ground it leads up to pays <paramref name="Toll"/> Credits with each settlement,
/// split between those who did the work by what they gave.
/// </summary>
public sealed record OpenRamp(int Toll) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Shares.Count > 0)
        {
            host.OpenRamp(Credits.Of(Toll), result.Shares);
        }
    }

    internal override EventEffect WithPrize(int perMille) => new OpenRamp((int)((long)Toll * perMille / 1000));

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && mode.Events?.ClosedRamp != null && Toll >= 0, owner);
}
