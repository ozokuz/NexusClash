using System;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about Shares.</summary>
public sealed partial class MatchDefinitions
{
    private const int MaxPerMille = 1000;

    // Not less than the plain price, for which it can be sold.
    private static bool IsHeldPrice(int perMille) => perMille is >= MaxPerMille and <= 10 * MaxPerMille;

    private static bool HasSaneLatePrices(ShareRecord shares)
    {
        int last = 0;
        foreach (LateSharePriceRecord late in shares.LatePrices)
        {
            if (late.FromSeconds <= last || !IsHeldPrice(late.HeldPricePerMille))
            {
                return false;
            }

            last = late.FromSeconds;
        }

        return true;
    }

    private static void ValidateBuyouts(MatchModeRecord mode)
    {
        BuyoutRecord? buyouts = mode.Economy?.Buyouts;
        if ((buyouts != null) != (mode.Victory == VictoryRuleKind.Buyout))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" needs both the rules for buyouts and the victory rule that goes by them, or neither.");
        }

        if (buyouts == null)
        {
            return;
        }

        if (mode.Economy!.Shares == null)
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" is won by buyouts but has no Shares to buy.");
        }

        if (buyouts.SharesNeeded is <= SideShares.Total / 2 or > SideShares.Total || buyouts.FinalCallSeconds < 1 || buyouts.TwoTeamFinalCallSeconds < 1
            || buyouts.NextCallPerMille is < 1 or > 1000 || buyouts.LeastFinalCallSeconds < 0 || buyouts.ClosingBellSeconds < 1 || buyouts.BellNoticeSeconds < 0)
        {
            throw new ArgumentException($"the buyouts of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }
    }

    private static void ValidateShares(MatchModeRecord mode)
    {
        if (mode.Economy?.Shares is not ShareRecord shares)
        {
            return;
        }

        // A held Share may not cost less than the plain price it can be sold for, or buying and selling in a circle would earn.
        if (shares.OpeningOwn is < 0 or > SideShares.Total || shares.WorthPerMille is < 0 or > MaxPerMille || shares.StepPerMille is < 0 or > MaxPerMille
            || shares.LeastPrice < 1 || !IsHeldPrice(shares.HeldPricePerMille) || shares.HolderPerMille is < 0 or > MaxPerMille
            || !HasSaneLatePrices(shares) || shares.WaitSeconds < 0 || shares.DividendPerMille is < 0 or > MaxPerMille / SideShares.Total)
        {
            throw new ArgumentException($"the Shares of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        if (mode.Economy.Worth == null)
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has Shares but no Worth for their price to follow.");
        }
    }
}
