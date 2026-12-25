using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Carrying from the local player, in a Match mode without a Stockpile: a right-click on an own Construction site has the selected Workers
/// bring what it lacks before they build, and Alt with a right-click has them carry Goods to a building, or away from a Station.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private bool GoodsLieInStores => ActiveMatch is { Definitions: MatchDefinitions definitions, Config: MatchConfig config }
        && definitions.ModeOrDefault(config.Mode).Stores != null;

    /// <summary>What a right-click on <paramref name="building"/> would have the selected Workers carry; empty when it means nothing of the kind.</summary>
    public string CarryHintFor(Building? building)
    {
        if (building is not { IsAlive: true, Shown: BuildingView shown } || building.Side != LocalSide || !GoodsLieInStores || CarriersOf(queued: false).Count == 0)
        {
            return string.Empty;
        }

        if (LacksGoodsThereAre(shown))
        {
            return $"Right-click to bring Goods and build the {building.DisplayName}";
        }

        return !building.IsUnderConstruction && TryFindEndsOfCarry(shown, out _, out EntityId from)
            ? from.IsNone ? $"Alt+right-click to carry Goods to the {building.DisplayName}" : $"Alt+right-click to carry Goods away from the {building.DisplayName}"
            : string.Empty;
    }

    /// <summary>Takes a right-click on the own <paramref name="building"/> as a Carry Order; false when it means something else.</summary>
    private bool TryRightClickCarry(Building building, bool altHeld, bool queued)
    {
        if (!GoodsLieInStores || building.Shown is not BuildingView shown || RefusalToGiveOrders() != null || CarriersOf(queued) is not { Count: > 0 } carriers)
        {
            return false;
        }

        if (!altHeld && !LacksGoodsThereAre(shown))
        {
            return false;
        }

        if (!TryFindEndsOfCarry(shown, out EntityId to, out EntityId from))
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.Carry, building, building.GlobalPosition);
        UnitCommandService.IssueCarryOrder(carriers, to, from, queued, ActiveMatch);
        if (building.IsUnderConstruction)
        {
            IssueQueuedOrderForLocalPlayer(carriers, MatchOrderKind.Build, building, building.GlobalPosition);
        }

        return true;
    }

    /// <summary>True for a Construction site that hasn't got all of its bill while the Side has some of what is missing.</summary>
    private bool LacksGoodsThereAre(BuildingView site) => site.StoreFor(StoreRole.Site) is StoreView brought
        && ActiveMatch?.LastView?.SideOf(site.Side)?.Goods is GoodAmounts have
        && brought.Limits.Any(due => brought.Held[due.Good] + brought.Coming[due.Good] < due.Amount && have[due.Good] > 0);

    /// <summary>Carrying means to <paramref name="building"/>, but away from one that only gives: a Station's Goods go to the nearest Depot.</summary>
    private bool TryFindEndsOfCarry(BuildingView building, out EntityId to, out EntityId from)
    {
        (to, from) = (building.Id, EntityId.None);
        if (building.Stores.Any(store => store.Role != StoreRole.OutTray))
        {
            return true;
        }

        if (building.StoreFor(StoreRole.OutTray) == null
            || ActiveMatch?.LastView?.Buildings.Where(each => each.Side == building.Side && each.StoreFor(StoreRole.Depot) != null)
                .MinBy(each => System.Numerics.Vector3.DistanceSquared(each.Position, building.Position)) is not BuildingView depot)
        {
            return false;
        }

        (to, from) = (depot.Id, building.Id);
        return true;
    }

    private List<Unit> CarriersOf(bool queued) => ActiveMatch is not { Definitions: MatchDefinitions definitions } ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown && definitions.GetUnit(CrewRules.JobFor(shown, queued)).Gathering != null)];
}
