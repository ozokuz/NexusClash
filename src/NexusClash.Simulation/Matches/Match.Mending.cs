using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Buildings that mend in a Match mode with supply: they pay for their HP with Goods out of their own trays, and stay as they are without
/// any. A damaged one asks its haulers for some. An HQ mends under attack too, for as long as it has something to mend with.
/// </summary>
public sealed partial class Match
{
    private void TickMending(BuildingState building)
    {
        if (Mode.Supply is not SupplyRecord supply || building.Side == SideId.Neutral || _stores?.At(building.Id)?.Heap != null)
        {
            building.AdvanceRecovery(TickRate.TickSeconds, Definitions.Rules);
            return;
        }

        MendWithGoods(building, supply);
    }

    /// <summary>Apart from <see cref="TickMending"/>, so that only a mode with supply allocates what this captures.</summary>
    private void MendWithGoods(BuildingState building, SupplyRecord supply)
    {
        MatchRulesRecord rules = Definitions.Rules;
        bool isHurt = building is { IsDamaged: true, IsUnderConstruction: false };
        if (building.AsksToMend != isHurt)
        {
            building.AsksToMend = isHurt;
            SizeMendingTray(building);
        }

        building.AdvanceMending(TickRate.TickSeconds, IsHq(building) ? 0f : rules.RecoveryDelaySeconds, rules.BuildingRegenFractionPerSecond, () => PayToMend(building, supply));
    }

    /// <summary>Makes room in the In-tray of <paramref name="building"/> for what it mends with, or none any more; an HQ or a Depot has it in store. One without trays gets one.</summary>
    private void SizeMendingTray(BuildingState building)
    {
        if (_stores is not LocalStores stores || stores.At(building.Id) is { Depot: not null })
        {
            return;
        }

        if (building.AsksToMend)
        {
            stores.Open(building.Id, building.Side, building.Position).InTray ??= stores.NewStore(StoreRole.InTray);
        }

        SizeTrays(building);
    }

    private IEnumerable<GoodAmount> MendingNeedsOf(BuildingState building)
    {
        if (!building.AsksToMend || Mode.Supply is not SupplyRecord supply)
        {
            yield break;
        }

        foreach (DefinitionId good in supply.MendGoods)
        {
            yield return new GoodAmount(good, supply.MendTray);
        }
    }

    /// <summary>Takes one of the Goods buildings mend with out of <paramref name="building"/>; returns the HP it pays for, 0 when it has none.</summary>
    private int PayToMend(BuildingState building, SupplyRecord supply)
    {
        GoodsContext at = new(building.Id, building.Position) { Reach = GoodsReach.Building };
        foreach (DefinitionId good in supply.MendGoods)
        {
            if (Goods.TryCharge(building.Side, at, good, 1))
            {
                return supply.HpPerGood;
            }
        }

        return 0;
    }
}
