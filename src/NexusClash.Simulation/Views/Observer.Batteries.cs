using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Batteries, Charging Stations and how long a Unit is supplied as their Team sees them.</summary>
public static partial class Observer
{
    private static BatteryView? BatteryOf(Match match, UnitState unit) => match.Mode.Batteries == null || unit.Battery is not BatteryState battery ? null
        : new BatteryView(battery.PerMille, (int)SimMath.Ceiling(battery.SecondsLeft), battery.AutoCharge, battery.GoesOn, battery.Phase, battery.Trouble);

    private static SupplyView? SupplyOf(Match match, UnitState unit) => match.SecondsOfSupplyOf(unit) is not int left ? null
        : new SupplyView(left, (unit.Pack?.Meals ?? 0) + (unit.Pack?.OtherMeals ?? 0), match.IsHungry(unit));

    private static ChargingView? ChargingOf(Match match, BuildingState building)
    {
        if (building.IsUnderConstruction || !match.IsCharger(building))
        {
            return null;
        }

        (int charging, int coming) = match.CountChargingAt(building);
        return new ChargingView(match.Definitions.GetBuilding(building.Definition).Charging!.Pads, charging, coming, match.ChargeShareOf(building) * 100 / PowerState.Full);
    }

    /// <summary>What <paramref name="unit"/> does about a battery, its own or another's; null when that is not what it is at.</summary>
    private static UnitActivity? BatteryActivityOf(Match match, UnitState unit)
    {
        if (unit.IsFlat)
        {
            return new UnitActivity(unit.HasSeized ? UnitActivityKind.Seized : UnitActivityKind.Flat);
        }

        if (unit.Battery is { IsCharging: true } battery)
        {
            DefinitionId? station = DefinitionOf(match, battery.Station);
            return new UnitActivity(
                battery.Phase switch
                {
                    ChargePhase.Going => UnitActivityKind.MovingToCharge,
                    ChargePhase.Waiting => UnitActivityKind.WaitingToCharge,
                    _ => battery.Trouble == ChargeTrouble.NoPower ? UnitActivityKind.WaitingToCharge : UnitActivityKind.Charging,
                },
                station);
        }

        if (match.RobotErrandOf(unit.Id) is not RobotErrand errand)
        {
            return null;
        }

        UnitActivityKind kind = !errand.Home.IsNone ? UnitActivityKind.CarryingRobot
            : unit.Mover.IsMoving ? UnitActivityKind.MovingToRobot
            : errand.Kind == RobotErrandKind.Push ? UnitActivityKind.PushingRobot
            : errand.Kind == RobotErrandKind.Carry ? UnitActivityKind.WaitingToCarryRobot
            : UnitActivityKind.MovingToRobot;
        return new UnitActivity(kind);
    }

    /// <summary>Where <paramref name="unit"/> goes for a battery; null when it doesn't.</summary>
    private static RoutePoint? BatteryPointOf(Match match, UnitState unit, SideId? viewer)
    {
        if (unit.Battery is { IsCharging: true } battery)
        {
            return TryLocate(match, battery.Station, viewer, out Vector3 station) ? new RoutePoint(MatchOrderKind.GoCharge, station) : null;
        }

        if (match.RobotErrandOf(unit.Id) is not RobotErrand errand)
        {
            return null;
        }

        MatchOrderKind kind = errand.Kind switch
        {
            RobotErrandKind.Give => MatchOrderKind.GiveCharge,
            RobotErrandKind.Push => MatchOrderKind.PushAside,
            _ => MatchOrderKind.CarryOff,
        };
        return TryLocate(match, errand.Home.IsNone ? errand.Robot : errand.Home, viewer, out Vector3 point) ? new RoutePoint(kind, point) : null;
    }
}
