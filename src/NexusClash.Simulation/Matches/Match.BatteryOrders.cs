using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What a player tells Units about their own batteries, and their air: whether they charge by themselves, to do it now, or to go on whatever happens.</summary>
public sealed partial class Match
{
    private OrderOutcome SubmitBatteryOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None && order.Kind == MatchOrderKind.GoCharge && !order.Target.IsNone)
        {
            rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? station);
            rejection = rejection != OrderRejection.None ? rejection
                : station == null || !IsCharger(station) ? OrderRejection.NotAChargingStation
                : !station.IsOperational ? OrderRejection.NotOperational
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            tally.Add(order.Kind == MatchOrderKind.GoOn && unit is { Battery: null, Air: AirState air } ? GoOn(unit, air)
                : unit.Battery is not BatteryState battery || Mode.Batteries is not BatteriesRecord rules ? OrderRejection.HasNoBattery : order.Kind switch
                {
                    MatchOrderKind.SetAutoCharge => SetAutoCharge(unit, battery, order.Value != 0),
                    MatchOrderKind.GoOn => GoOn(unit, battery),
                    _ => GoCharge(unit, battery, rules, order.Target),
                });
        }

        return tally.Outcome();
    }

    private OrderRejection SetAutoCharge(UnitState unit, BatteryState battery, bool isOn)
    {
        battery.AutoCharge = isOn;
        battery.LookAgainAt = 0;
        battery.Trouble = isOn && battery.Trouble == ChargeTrouble.StaysOut ? ChargeTrouble.None : battery.Trouble;
        if (!isOn && battery.Phase is ChargePhase.Going or ChargePhase.Waiting or ChargePhase.PullingIn)
        {
            StopCharging(unit);
        }

        return OrderRejection.None;
    }

    /// <summary>Whatever its battery says, <paramref name="unit"/> goes on with what it did before it left to charge, until that is done.</summary>
    private OrderRejection GoOn(UnitState unit, BatteryState battery)
    {
        StopCharging(unit);
        battery.GoesOn = true;
        battery.Trouble = ChargeTrouble.None;
        return OrderRejection.None;
    }

    private OrderRejection GoCharge(UnitState unit, BatteryState battery, BatteriesRecord rules, EntityId station)
    {
        if (battery.Charge >= battery.Full)
        {
            return OrderRejection.BatteryFull;
        }

        battery.GoesOn = false;
        return TryGoToCharge(unit, battery, rules, station) ? OrderRejection.None : OrderRejection.NoStationInReach;
    }
}
