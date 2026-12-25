using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about contracts, Traders and the Broker's Office.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateDeals(MatchModeRecord mode)
    {
        if (mode.Economy?.Contracts is ContractsRecord contracts
            && !(contracts.Offers >= 1 && contracts.OpensAtSeconds >= 0 && contracts.RefillSeconds >= 0 && contracts.PenaltyPerMille >= 0
                && IsRange(contracts.LeastWorth, contracts.MostWorth) && IsRange(contracts.LeastPricePerMille, contracts.MostPricePerMille)
                && IsRange(contracts.LeastTermSeconds, contracts.MostTermSeconds) && contracts.LastCallSeconds >= 0 && contracts.LastCallSeconds < contracts.LeastTermSeconds))
        {
            throw new ArgumentException($"the contracts of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        if (mode.Economy?.Traders is TradersRecord traders
            && !(traders.Times.IsSound && traders.Landings is { Count: >= 1, Cells: >= 1, ClearCells: >= 0, UnfairPerMille: >= 0, LeastSpacing: >= 0 }
                && traders.QueueReach > 0f && traders.GoodsPerBill >= 1 && traders.BillSeconds >= 0f && traders.WantsPerMille is >= 0 and <= 1000
                && IsRange(traders.LeastWorth, traders.MostWorth) && IsRange(traders.LeastPaidPerMille, traders.MostPaidPerMille)
                && IsRange(traders.LeastAskedPerMille, traders.MostAskedPerMille)))
        {
            throw new ArgumentException($"the Traders of Match mode \"{mode.Id}\" have a number that makes no sense, or come before the last one is gone.");
        }

        if (mode.Economy?.Brokerage is { LoanAmount: < 1 } or { ReturnSeconds: < 1 } or { WatchChangeSeconds: < 0 })
        {
            throw new ArgumentException($"the Broker's Office of Match mode \"{mode.Id}\" has a number that makes no sense.");
        }
    }

    private static bool IsRange(int least, int most) => least >= 1 && most >= least;
}
