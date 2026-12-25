using System;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about Shares.</summary>
public sealed partial class MatchDefinitions
{
    private const int MaxPerMille = 1000;

    private static void ValidateShares(MatchModeRecord mode)
    {
        if (mode.Economy?.Shares is not ShareRecord shares)
        {
            return;
        }

        // A held Share may not cost less than the plain price it can be sold for, or buying and selling in a circle would earn.
        if (shares.OpeningOwn is < 0 or > SideShares.Total || shares.WorthPerMille is < 0 or > MaxPerMille || shares.StepPerMille is < 0 or > MaxPerMille
            || shares.LeastPrice < 1 || shares.HeldPricePerMille is < MaxPerMille or > 10 * MaxPerMille || shares.HolderPerMille is < 0 or > MaxPerMille
            || shares.WaitSeconds < 0 || shares.DividendPerMille is < 0 or > MaxPerMille / SideShares.Total)
        {
            throw new ArgumentException($"the Shares of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        if (mode.Economy.Worth == null)
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has Shares but no Worth for their price to follow.");
        }
    }
}
