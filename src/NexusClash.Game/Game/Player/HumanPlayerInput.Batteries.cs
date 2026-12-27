using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Right-clicks about batteries: a friend's low or flat Robot gets some charge from a selected one, or is pushed off the road; a flat one of
/// an enemy is carried off by two; and a place to charge gets the selected Robots.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What has a Robot standing in the way, for want of charge or of care.</summary>
    private const UnitConditionFlags StandsStill = UnitConditionFlags.Flat | UnitConditionFlags.Seized;

    /// <summary>What a right-click on <paramref name="unit"/> does for its battery; empty when nothing.</summary>
    public string RobotHintFor(Unit unit)
    {
        if (BatteryOrderFor(unit, otherHeld: false, out _) is MatchOrderKind plain)
        {
            bool isFlat = unit.Shown!.Conditions.HasFlag(UnitConditionFlags.Flat);
            return plain switch
            {
                MatchOrderKind.GiveCharge => $"Right-click to give the {unit.DisplayName} some charge{(isFlat && OtherClickTo("push it aside") is { Length: > 0 } other ? $"  •  {other}" : string.Empty)}",
                MatchOrderKind.PushAside => $"Right-click to push the {unit.DisplayName} aside",
                _ => $"Right-click to carry the {unit.DisplayName} home",
            };
        }

        return BatteryOrderFor(unit, otherHeld: true, out _) == MatchOrderKind.CarryOff ? OtherClickTo($"carry the {unit.DisplayName} home") : string.Empty;
    }

    /// <summary>What a right-click on <paramref name="building"/> does for the selected Robots; empty when they don't charge there.</summary>
    public string ChargeHintFor(Building? building) => building != null && ChargesAt(building).Count > 0 ? $"Right-click to charge at the {building.DisplayName}" : string.Empty;

    private bool TryRightClickRobot(Unit clicked, bool otherHeld)
    {
        if (RefusalToGiveOrders() != null || BatteryOrderFor(clicked, otherHeld, out List<EntityId> able) is not MatchOrderKind kind)
        {
            return false;
        }

        GiveBatteryOrder(kind, able, clicked.Id, null, clicked.GlobalPosition);
        return true;
    }

    private bool TryRightClickCharger(Building building)
    {
        if (RefusalToGiveOrders() != null || ChargesAt(building) is not { Count: > 0 } able)
        {
            return false;
        }

        GiveBatteryOrder(MatchOrderKind.GoCharge, able, building.Id, building, building.GlobalPosition);
        return true;
    }

    private void GiveBatteryOrder(MatchOrderKind kind, List<EntityId> able, EntityId target, Building? building, Godot.Vector3 at)
    {
        SetRetrainJob(null);
        PingOrder(kind, building, at);
        MatchController match = ActiveMatch!;
        match.Submit(MatchOrder.ForUnits(kind, LocalSide, able, target), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }

    /// <summary>What the selected Units would do about the battery of <paramref name="clicked"/>, and who of them; null for nothing, so that the click means something else.</summary>
    private MatchOrderKind? BatteryOrderFor(Unit clicked, bool otherHeld, out List<EntityId> able)
    {
        able = [];
        if (clicked is not { IsAlive: true, Shown: UnitView robot } || ActiveMatch is not { HasMatchEnded: false, Definitions: { } definitions, BatteryRules: { } rules } match || robot.Side == SideId.Neutral)
        {
            return null;
        }

        bool isFlat = robot.Conditions.HasFlag(UnitConditionFlags.Flat);
        List<UnitView> others = [.. _selection.SelectedUnits.Select(unit => unit.Shown).OfType<UnitView>()
            .Where(unit => unit.Id != robot.Id && unit.Side == LocalSide && (unit.Conditions & StandsStill) == 0)];
        if (!MatchController.AreAllied(match, robot.Side, LocalSide))
        {
            // Those with weapons shoot at it, unless they are told otherwise.
            able = [.. others.Where(unit => definitions.GetUnit(unit.Definition).Hero == null).Select(unit => unit.Id)];
            return isFlat && able.Count >= rules.Carriers && (otherHeld || others.TrueForAll(unit => definitions.GetUnit(unit.Definition).Weapon == null)) ? MatchOrderKind.CarryOff : null;
        }

        List<EntityId> givers = [.. others.Where(unit => unit.Detail?.Battery is { PerMille: > 0 }).Select(unit => unit.Id)];
        if (givers.Count > 0 && !(otherHeld && isFlat) && (isFlat || robot.Detail?.Battery is { } low && low.PerMille < rules.HelpPerMille))
        {
            able = givers;
            return MatchOrderKind.GiveCharge;
        }

        able = [.. others.Select(unit => unit.Id)];
        return (robot.Conditions & StandsStill) != 0 && able.Count > 0 ? MatchOrderKind.PushAside : null;
    }

    /// <summary>Who of the selected would charge at <paramref name="building"/>. An HQ is clicked for other things too: there only those with little left do.</summary>
    private List<EntityId> ChargesAt(Building building)
    {
        if (building is not { IsAlive: true, Shown: { Detail.Charging: not null } shown } || shown.Side != LocalSide || SelectionBringsCargoTo(building))
        {
            return [];
        }

        int under = building.IsHq ? ActiveMatch?.BatteryRules?.HelpPerMille ?? 0 : 1000;
        return [.. _selection.SelectedUnits.Where(unit => unit.Side == LocalSide && unit.Shown?.Detail?.Battery is { PerMille: > 0 } battery && battery.PerMille < under).Select(unit => unit.Id)];
    }
}
