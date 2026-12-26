using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Player;

/// <summary>Right-clicks on an own building with work to do by hand: the selected Units that build turn the wheel of a Generator whose fire went out, or empty a catcher.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="building"/> does when it has work to do by hand; empty when it hasn't, or nobody who builds is selected.</summary>
    public string HandWorkHintFor(Building? building) => SelectedBuilders().Count == 0 ? PostHintFor(building) : HandWorkAt(building) switch
    {
        MatchOrderKind.StartGenerator => $"Right-click to turn the wheel of the {building!.DisplayName}",
        MatchOrderKind.EmptyCatcher => $"Right-click to empty the {building!.DisplayName}",
        _ => string.Empty,
    };

    private MatchOrderKind? HandWorkAt(Building? building) =>
        building is not { IsAlive: true, IsUnderConstruction: false } || building.Side != LocalSide ? null
        : building.Shown?.Power?.Detail?.ColdStart != null ? MatchOrderKind.StartGenerator
        : building.Shown?.KnowHow?.CaughtPercent > 0 ? MatchOrderKind.EmptyCatcher : null;

    /// <summary>Takes a right-click on the own <paramref name="building"/> as an Order to do that work; false when it has none, or nobody selected builds.</summary>
    private bool TryRightClickHandWork(Building building)
    {
        if (HandWorkAt(building) is not MatchOrderKind work || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedBuilders() is not { Count: > 0 } able)
        {
            return false;
        }

        SetRetrainJob(null);
        PingOrder(work, building, building.GlobalPosition);
        match.Submit(
            MatchOrder.ForUnits(work, LocalSide, [.. able.Select(unit => unit.Id)], building.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    private string PostHintFor(Building? building) => building != null && !SelectionFillsPacksAt(building) && FightersToPostAt(building).Count > 0 ? $"Right-click to give them a post at the {building.DisplayName}" : string.Empty;

    /// <summary>The selected fighters, if <paramref name="building"/> is one of their Side with a place for a post and nobody else is selected.</summary>
    private List<Unit> FightersToPostAt(Building building) =>
        building is { IsAlive: true, IsUnderConstruction: false } && building.Side == LocalSide && ActiveMatch is { Definitions: MatchDefinitions definitions } match
            && match.EffectOf<PostFighters>(LocalSide) != null && definitions.GetBuilding(building.Type).KnowHow is { PostPlaces: > 0 } record && (building.Shown?.KnowHow?.Posted ?? 0) < record.PostPlaces
            && _selection.SelectedUnits.All(unit => unit.Shown is UnitView shown && definitions.GetUnit(shown.Definition) is { Weapon: not null, Gathering: null, Hero: null })
            ? [.. _selection.SelectedUnits] : [];

    /// <summary>Gives the selected fighters a post at <paramref name="building"/>; false when that is no place for one or somebody else is selected too.</summary>
    private bool TryRightClickPost(Building building)
    {
        if (FightersToPostAt(building) is not { Count: > 0 } fighters || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        PingOrder(MatchOrderKind.TakePost, building, building.GlobalPosition);
        match.Submit(
            MatchOrder.ForUnits(MatchOrderKind.TakePost, LocalSide, [.. fighters.Select(unit => unit.Id)], building.Id),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }
}
