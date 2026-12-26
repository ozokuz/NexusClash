using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Who did the job is paid what it asked for, shared with a partner by the worth of what each brought. Who didn't pays <paramref name="FinePerMille"/> thousandths of it, and what was brought goes back.
/// </summary>
public sealed record PayTender(int FinePerMille) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Bids is not [FinalBid job])
        {
            return;
        }

        if (!job.IsWinner)
        {
            host.Charge(job.Side, new Credits(job.Price.Hundredths * FinePerMille / 1000));
            foreach (CratesBrought crates in result.Crates)
            {
                host.GiveBack(crates.Side, crates.Good, crates.Count);
            }

            return;
        }

        long worth = SimMath.Max(1L, result.Crates.Sum(crates => crates.Price.Hundredths * crates.Count));
        foreach (IGrouping<SideId, CratesBrought> side in result.Crates.GroupBy(crates => crates.Side).OrderBy(side => side.Key))
        {
            host.PayForGoods(side.Key, new Credits(job.Price.Hundredths * side.Sum(crates => crates.Price.Hundredths * crates.Count) / worth));
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && FinePerMille is >= 0 and <= 1000, owner);
}
