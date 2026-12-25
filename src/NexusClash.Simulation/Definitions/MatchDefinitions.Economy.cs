using System;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about the Market.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateMarket()
    {
        foreach (GoodRecord good in Goods)
        {
            if (good.Price is < 0 or > MarketPrices.MaxPrice || good.NormalShelf is < 0 or > MarketPrices.MaxShelf || (good.Price > 0) != (good.NormalShelf > 0))
            {
                throw new ArgumentException($"Good \"{good.Id}\" needs both a price and a normal Shelf to be on the Market, or neither.");
            }
        }

        foreach (FactionRecord faction in Factions)
        {
            if (faction.Upkeep is not UpkeepRecord upkeep)
            {
                continue;
            }

            RequireGood(upkeep.Good, $"the Upkeep of Faction \"{faction.Id}\"");
            if (upkeep.OtherGood is DefinitionId other)
            {
                RequireGood(other, $"the Upkeep of Faction \"{faction.Id}\"");
            }

            if (upkeep.UnitsPerGood < 1)
            {
                throw new ArgumentException($"the Upkeep of Faction \"{faction.Id}\" is for no Units.");
            }
        }
    }

    private void ValidateEconomy(MatchModeRecord mode)
    {
        if (mode.Economy is not EconomyRecord economy)
        {
            return;
        }

        if (economy.OpeningCredits < 0 || economy.StockpileRoom < 1 || economy.SettlementSeconds < 1 || economy.ExchangeCells < 1 || economy.ExchangeClearCells < 1
            || economy.SaleFeePerMille is < 0 or > 1000 || economy.ShelfDriftPerMille is < 0 or > 1000
            || economy.LineTradesPerSecond is < 1 or > TickRate.TicksPerSecond || economy.LineTradeAmount < 1 || economy.PriceSampleSeconds < 1 || economy.PriceSamples < 1
            || economy.LargeTrade < 1 || economy.TickerLength < 1)
        {
            throw new ArgumentException($"the economy of Match mode \"{mode.Id}\" has a number that makes no sense.");
        }

        if (economy.Worth is { ClaimCredits: < 0 } or { BuildingSharePerMille: < 0 or > 1000 } or { DebtFactor: < 0 } or { UpdateSeconds: < 1 }
            || economy.Debt is { InterestPerMille: < 0 or > 1000 } or { LimitPerMille: < 0 or > 1000 } or { SaleOneIn: < 1 }
            || (economy.Debt != null && economy.Worth == null))
        {
            throw new ArgumentException($"the Worth or the Debt of Match mode \"{mode.Id}\" has a number that makes no sense, or a Debt limit without Worth to measure it by.");
        }

        if (economy.Heroes is { HomeCredits: < 0 } or { FromSeconds: < 0 } or { SupportCooldownSeconds: < 0 } or { RaceWeight: < 1 })
        {
            throw new ArgumentException($"the Heroes of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        if (economy.Partners is { SendFeePerMille: < 0 or > 1000 })
        {
            throw new ArgumentException($"the fee between partners in Match mode \"{mode.Id}\" is no share.");
        }

        ValidateShares(mode);
        foreach (FactionRecord faction in Factions)
        {
            if (faction.Upkeep is UpkeepRecord upkeep && !GetGood(upkeep.Good).IsOnMarket)
            {
                throw new ArgumentException($"Faction \"{faction.Id}\" pays its Upkeep in \"{upkeep.Good}\", which it couldn't buy.");
            }
        }
    }
}
