using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Pays everybody who still plays <paramref name="Amount"/> Credits when all of them did it together, and nobody when they failed.</summary>
public sealed record PayEverybody(int Amount) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in host.Sides)
        {
            if (!result.IsFailed && !host.IsOut(side))
            {
                host.Pay(side, Credits.Of(Amount));
            }
        }
    }

    internal override EventEffect WithPrize(int perMille) => new PayEverybody((int)((long)Amount * perMille / 1000));

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && Amount >= 1, owner);
}
