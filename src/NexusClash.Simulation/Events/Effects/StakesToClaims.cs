using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Each stake gives its Claims to who holds it. Several share them evenly, and what doesn't divide is paid out to them at <paramref name="ClaimCredits"/> a Claim. The Claims of a stake that nobody holds are for sale from now on, for
/// <paramref name="SalePrice"/> Credits each.
/// </summary>
public sealed record StakesToClaims(int ClaimCredits, int SalePrice) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        Dictionary<SideId, int> claims = [];
        Dictionary<SideId, long> hundredths = [];
        foreach (HeldStake stake in result.Stakes)
        {
            foreach (SideId side in stake.Holders)
            {
                claims[side] = claims.GetValueOrDefault(side) + (stake.Claims / stake.Holders.Count);
                hundredths[side] = hundredths.GetValueOrDefault(side) + (Credits.Of(ClaimCredits).Hundredths * (stake.Claims % stake.Holders.Count) / stake.Holders.Count);
            }
        }

        foreach (SideId side in claims.Keys.Order())
        {
            host.GiveClaims(side, claims[side]);
            host.Pay(side, new Credits(hundredths[side]));
        }

        if (result.Stakes.Where(stake => stake.Holders.Count == 0).Sum(stake => stake.Claims) is > 0 and int left)
        {
            host.OfferClaims(left, Credits.Of(SalePrice));
        }
    }

    internal override bool Suits(EconomyRecord economy) => economy.Land != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy?.Land != null && ClaimCredits >= 0 && SalePrice >= 1, owner);
}
