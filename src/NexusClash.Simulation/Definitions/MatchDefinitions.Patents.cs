using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about its Auction House and Patents.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>The most a card may make of a held Share's price, in thousandths, which keeps the sums within 64 bits.</summary>
    private const int MostHeldShareRaise = 10_000;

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

        HashSet<DefinitionId> named = [];
        foreach (CardRecord card in patents.Catalogue)
        {
            if (!named.Add(card.Id) || mode.Economy.Schemes?.Find(card.Id) != null)
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" has two cards named \"{card.Id}\".");
            }

            if (card.Target != CardTargetKind.OwnSide || card.NoticeSeconds != 0 || card.Seconds != 0 || card.Effects.Count == 0)
            {
                throw new ArgumentException($"Patent \"{card.Id}\" of Match mode \"{mode.Id}\" has to work on its owner's Side from the start and without end, and to do something.");
            }

            foreach (CardEffect effect in card.Effects)
            {
                if (effect is LowerSideCost { PerMille: < 0 or > 1000 } or DigEmptyDeposits { SpeedPerMille: < 1 or > 1000 } or RaiseHeldSharePrice { PerMille: < 1000 or > MostHeldShareRaise }
                    or DelaySales { Seconds: < 1 } or BrandGood { PerMille: < 1 or > 1000 } or ReplaceRawGoods { EverySeconds: < 1 } or RunWithoutCrew { Buildings: < 1 } or HearNewsEarly { Seconds: < 1 } or FoldBuildings { Seconds: < 1 })
                {
                    throw new ArgumentException($"Patent \"{card.Id}\" of Match mode \"{mode.Id}\" has an effect with a number that makes no sense.");
                }
            }
        }
    }
}
