using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner a Patent nobody owns yet, drawn by the Event seed. One that is under the hammer isn't among them.</summary>
public sealed record GivePatent : EventEffect
{
    internal override OrderRejection Check(IEventHost host, SideId side) => host.HasFreePatent() ? OrderRejection.None : OrderRejection.NoPatentLeft;

    internal override void Apply(IEventHost host, ContestResult result) => host.GiveFreePatent(result);

    internal override bool Suits(EconomyRecord economy) => economy.Patents != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy?.Patents != null, owner);
}
