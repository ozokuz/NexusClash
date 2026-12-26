using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Piles from the local player: a right-click on one sends the selected Units that gather its Good, and
/// Units that all carry such a Good bring it in with a right-click on a building that takes it. Where Goods lie in stores every Worker and
/// every fighter takes any of them.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>"Right-click to gather 12 Scrap (gone in 85 s)" for <paramref name="pile"/> under the cursor; empty when nobody selected gathers its Good.</summary>
    public string PileHintFor(Pile pile)
    {
        if (ActiveMatch is not { HasMatchEnded: false, Config: MatchConfig config } || GatherersOf(pile.Good, queued: false).Count == 0)
        {
            return string.Empty;
        }

        return $"Right-click to {(GoodsLieInStores ? "pick up" : "gather")} {pile.Amount} {config.Goods.GetDisplayName(pile.Good)} (gone in {Mathf.CeilToInt(pile.SecondsLeft)} s)";
    }

    /// <summary>Takes a right-click on <paramref name="pile"/> as an Order for the selected Units that gather its Good; the rest keep to what they do. False when nobody selected does, so the click means the ground.</summary>
    private bool TryRightClickPile(Pile pile, bool queued, Vector2? cursorPos)
    {
        List<Unit> able = GatherersOf(pile.Good, queued);
        if (able.Count == 0 || RefusalToGiveOrders() != null)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(MatchOrderKind.GatherPile, null, pile.GlobalPosition);
        if (queued && !AnyCanTake(able, MatchOrderKind.GatherPile, out string refusal))
        {
            OrderRefusedAtCursor?.Invoke(refusal, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return true;
        }

        UnitCommandService.IssueGatherPileOrder(able, pile.Id, queued, ActiveMatch);
        return true;
    }

    private List<Unit> GatherersOf(DefinitionId good, bool queued) =>
        ActiveMatch is not { Definitions: MatchDefinitions definitions } ? []
        : [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown
            && definitions.GetUnit(CrewRules.JobFor(shown, queued)) is var job
            && (GoodsLieInStores ? job.Gathering != null || job.Stealing != null : job.Gathering?.Goods.Contains(good) == true))];

    /// <summary>True when every selected Unit carries the Good Workers bring <paramref name="building"/> from Piles.</summary>
    private bool SelectionBringsCargoTo(Building building) =>
        building.Definition is { DeliveryGood.Length: > 0 } definition
        && _selection.SelectedUnits.All(unit => unit.Shown?.Detail is { CargoAmount: > 0, Cargo: { } cargo } && cargo == AuthoredGoods.ToOptionalId(definition.DeliveryGood));

    /// <summary>True for an HQ or a Depot when somebody selected can fill a Pack there.</summary>
    private bool SelectionFillsPacksAt(Building building) =>
        ActiveMatch is { Definitions: MatchDefinitions definitions, Config: MatchConfig config } && definitions.ModeOrDefault(config.Mode).Supply != null
        && building.Shown?.Stores.Any(store => store.Role == StoreRole.Depot) == true
        && _selection.SelectedUnits.Any(unit => unit.CanRearm);
}
