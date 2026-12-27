using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner <paramref name="Amounts"/>; when two share, each its half.</summary>
public sealed record GiveGoods(GoodAmounts Amounts) : EventEffect
{
    internal override IEnumerable<GoodAmount> Goods => Amounts;

    internal override EventEffect Broken(int percent) => new GiveGoods([.. Goods.Select(each => each with { Amount = PartOf(each.Amount, percent) })]);

    internal override void Apply(IEventHost host, ContestResult result) => host.GiveGoods(result, Amounts);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Amounts.Count > 0 && Amounts.Total > 0, owner);
}
