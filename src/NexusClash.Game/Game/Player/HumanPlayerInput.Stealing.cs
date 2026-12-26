using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Stealing from the local player: a right-click on an enemy building with Goods to take sends the selected Units that steal to rob it
/// and the rest to attack it, and Units that all carry stolen Goods bring them in with a right-click on a building that takes them.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>"Right-click to steal from the Wood Station"; empty when nobody selected steals or there is nothing to rob.</summary>
    public string StealHintFor(Building? building) =>
        building is { IsAlive: true } && !MatchController.AreAllied(ActiveMatch, building.Side, LocalSide) && IsEnemyVisibleToPlayer(building)
        && ActiveMatch is { HasMatchEnded: false } && CanBeRobbed(building) && ThievesOf(queued: false).Count > 0
            ? $"Right-click to steal from the {building.DisplayName}"
            : string.Empty;

    /// <summary>Takes a right-click on the visible enemy <paramref name="building"/> as an Order to steal for those selected who can; false when nobody does, so the click means an attack.</summary>
    private bool TryRightClickSteal(Building building, bool queued, Vector2? cursorPos)
    {
        List<Unit> thieves = CanBeRobbed(building) ? ThievesOf(queued) : [];
        if (thieves.Count == 0 || RefusalToGiveOrders() != null)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.Steal, building, building.GlobalPosition);
        List<Unit> fighters = [.. _selection.SelectedUnits.Where(unit => !thieves.Contains(unit))];
        if (queued)
        {
            IssueQueuedOrderForLocalPlayer(thieves, MatchOrderKind.Steal, building, building.GlobalPosition, cursorPos);
        }
        else
        {
            UnitCommandService.IssueStealOrder(thieves, building, ActiveMatch);
        }

        if (fighters.Count > 0 && queued)
        {
            IssueQueuedOrderForLocalPlayer(fighters, MatchOrderKind.Attack, building, building.GlobalPosition, cursorPos);
        }
        else if (fighters.Count > 0)
        {
            IssueAttackOrderForLocalPlayer(fighters, building);
        }

        return true;
    }

    /// <summary>The selected Units whose job it is to steal, and with <paramref name="orRaiders"/> also every fighter that can in this Match mode.</summary>
    private List<Unit> ThievesOf(bool queued, bool orRaiders = false) =>
        ActiveMatch is not { Definitions: MatchDefinitions definitions } ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown
            && definitions.GetUnit(CrewRules.JobFor(shown, queued)).Stealing is { } stealing && (orRaiders || stealing.GoesBack))];

    private bool CanBeRobbed(Building building) =>
        building.Side != SideId.Neutral && !building.IsUnderConstruction && ActiveMatch is { Definitions: MatchDefinitions definitions } && definitions.CanBeRobbed(building.Type);

    private bool SelectionBringsStolenGoodsTo(Building building) =>
        (GoodsLieInStores ? building.Shown?.StoreFor(StoreRole.Depot) != null : building.Definition is { IsHq: true } or { TakesStolenGoods: true })
        && _selection.SelectedUnits.All(unit => unit.Shown?.Conditions.HasFlag(UnitConditionFlags.CarriesStolenGoods) == true);
}
