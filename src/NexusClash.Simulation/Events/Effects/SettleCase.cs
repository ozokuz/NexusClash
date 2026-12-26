using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Side that did the winner the most harm in the last <paramref name="WithinSeconds"/> pays all of that back, at <paramref name="PerMille"/> thousandths, as far as it has it. Nobody can bring a case who was done no harm.</summary>
public sealed record SettleCase(int WithinSeconds, int PerMille) : EventEffect
{
    internal override OrderRejection Check(IEventHost host, SideId side) => host.HasCase(side, WithinSeconds) ? OrderRejection.None : OrderRejection.NobodyToSue;

    internal override void Apply(IEventHost host, ContestResult result) => host.SettleCase(result, WithinSeconds, PerMille);

    /// <summary>Without combat only Schemes do harm.</summary>
    internal override bool Suits(EconomyRecord economy) => economy.Schemes != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && WithinSeconds >= 1 && PerMille >= 1, owner);
}
