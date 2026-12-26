using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Choices of the Quiet Glades do that nothing else did before (<see cref="IEventHost"/>).</summary>
public sealed partial class Match
{
    void IEventHost.PlayCardFor(ContestResult result, PlayCardFor play)
    {
        foreach (SideId side in result.Winners)
        {
            PutInPlay(play.Card, new CardTarget(Side: side));
        }
    }
}
