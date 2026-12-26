using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner <paramref name="Claims"/> Claims for nothing.</summary>
public sealed record GiveClaims(int Claims) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.GiveClaims(side, Claims);
        }
    }

    internal override bool Suits(EconomyRecord economy) => economy.Land != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Claims >= 1 && mode.Economy != null, owner);
}
