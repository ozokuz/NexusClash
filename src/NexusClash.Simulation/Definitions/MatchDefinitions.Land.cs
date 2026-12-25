using System;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about Claims, Charters, Freight and Warehouses.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateLand(MatchModeRecord mode)
    {
        FreightRecord? freight = mode.Economy?.Freight;
        if ((mode.Logistics == LogisticsKind.FreightedStockpile && freight == null) || freight is { HundredthsPerGood: < 0 } or { Cells: < 1 })
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" takes Freight and doesn't say what a sensible one costs.");
        }

        if (mode.Economy is not { Land: LandRecord land } economy)
        {
            return;
        }

        if (land.OpeningClaims < 1 || land.ClaimsPerCharter < 0 || land.StakeSeconds < 1 || land.TakeDownSeconds < 1 || land.Charters.Any(charter => charter.Credits < 0))
        {
            throw new ArgumentException($"the land rules of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        foreach (CharterRecord charter in land.Charters)
        {
            RequireGoods(charter.Goods, $"a Charter of Match mode \"{mode.Id}\"");
        }

        RequireWayToPay(mode, economy, land);
    }

    /// <summary>Whatever costs more of one Good than a Stockpile holds needs a Warehouse, and the Warehouse itself has to fit.</summary>
    private void RequireWayToPay(MatchModeRecord mode, EconomyRecord economy, LandRecord land)
    {
        bool Fits(GoodAmounts cost)
        {
            foreach (GoodAmount amount in cost)
            {
                if (amount.Amount > economy.StockpileRoom && GetGood(amount.Good).IsOnMarket)
                {
                    return false;
                }
            }

            return true;
        }

        if (mode.Buildings.Any(id => GetBuilding(id) is { StockpileRoom: > 0 } warehouse && Fits(warehouse.Cost)))
        {
            return;
        }

        if (land.Charters.Any(charter => !Fits(charter.Goods)) || Buildings.Any(building => building.Buildable && !Fits(building.Cost)))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has something that costs more than a Stockpile holds, and no Warehouse that a Side could pay for first.");
        }
    }

    /// <summary>
    /// What a <paramref name="unit"/> does in the crew of <paramref name="building"/> when a Side of <paramref name="owner"/> has it; null when it
    /// can't join. In a building of another Faction, which a Side can only have bought, any Unit that builds stands in for the first
    /// Unit of its crew: the buyer has none of those.
    /// </summary>
    public CrewMemberRecord? CrewMemberOf(FactionRecord owner, BuildingRecord building, DefinitionId unit)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(building);
        if (building.Crew is not CrewRecord crew)
        {
            return null;
        }

        CrewMemberRecord? own = crew.MemberOf(unit);
        return own == null && crew.Members.Count > 0 && building.Id != owner.Hq && !owner.CanPlace(building.Id) && GetUnit(unit).CanBuild
            ? crew.Members[0] with { Unit = unit }
            : own;
    }
}
