using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about its Auction House and Patents.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidatePatents(MatchModeRecord mode)
    {
        if (mode.Economy?.Patents is not PatentsRecord patents)
        {
            return;
        }

        if (patents.OpenSeconds < 1 || patents.BidSeconds < 1 || patents.BidStep < 1 || patents.LosersPerMille is < 0 or > 1000 || patents.LicenceSeconds < 1
            || patents.MostLicenceCredits < 0 || patents.Lots.Count == 0)
        {
            throw new ArgumentException($"the Auction House of Match mode \"{mode.Id}\" has a number that makes no sense, or nothing to sell.");
        }

        int last = 0;
        foreach (LotRecord lot in patents.Lots)
        {
            if (lot.AtSeconds < last || !Enum.IsDefined(lot.Kind))
            {
                throw new ArgumentException($"the Auction House of Match mode \"{mode.Id}\" sells its lots out of order, or one that is nothing.");
            }

            last = lot.AtSeconds;
        }

        foreach (CardRecord card in patents.Catalogue)
        {
            card.RequireSane($"Match mode \"{mode.Id}\"");
            if (card.Target != CardTargetKind.OwnSide || card.NoticeSeconds != 0 || card.Seconds != 0)
            {
                throw new ArgumentException($"Patent \"{card.Id}\" of Match mode \"{mode.Id}\" has to work on its owner's Side from the start and without end.");
            }
        }
    }
}
