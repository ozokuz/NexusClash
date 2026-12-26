using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Charging. A Unit whose battery is low goes to the Charging Station that gets it back soonest, as one with an empty Magazine goes to
/// Rearm, and then takes up what it did. The pads take those in the order they came; the others wait on free ground beside the
/// station, never on a road, and use no charge meanwhile. A Unit that can't get there before it is flat says so when it turns low.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many Units look for a way to a station in one tick.</summary>
    private const int ChargeLooksPerTick = 1;

    /// <summary>How often those who wait look whether a pad is free.</summary>
    private const int WaitingLookTicks = 5;

    private readonly List<(float Seconds, BuildingState Building)> _chargers = [];

    /// <summary>How many Units may still look for a station in this tick. Set anew before each one, so not walked.</summary>
    private int _chargeLooksLeft;

    /// <summary>True for a finished building where the Units of its Side can charge.</summary>
    internal bool IsCharger(BuildingState building) => ChargingOf(building) != null;

    /// <summary>The pads of <paramref name="building"/> and how long a battery takes there; null when nobody charges at it.</summary>
    internal ChargingRecord? ChargingOf(BuildingState building) => Mode.Batteries == null ? null : Definitions.GetBuilding(building.Definition).Charging;

    /// <summary>The share of its full speed at which <paramref name="station"/> charges, in thousandths. One that uses no power, as it has its own dynamo, always goes at full speed.</summary>
    internal int ChargeShareOf(BuildingState station) => PowerUseOf(station).Amount == 0 ? PowerState.Full : station.Power.Share;

    /// <summary>How many Units stand on the pads of <paramref name="station"/>, and how many more wait there or are on their way.</summary>
    internal (int Charging, int Coming) CountChargingAt(BuildingState station)
    {
        (int charging, int coming) = (0, 0);
        foreach (UnitState unit in _units)
        {
            if (unit.Battery is { IsCharging: true } battery && battery.Station == station.Id && unit.IsAlive)
            {
                charging += battery.Phase == ChargePhase.Charging ? 1 : 0;
                coming += battery.Phase is ChargePhase.Charging or ChargePhase.PullingOut ? 0 : 1;
            }
        }

        return (charging, coming);
    }

    /// <summary>True for a Unit that goes to charge as soon as its hands are free, so nobody gives it a new load.</summary>
    private bool IsAboutToCharge(UnitState unit) => Mode.Batteries is BatteriesRecord rules && unit.Battery is { AutoCharge: true, GoesOn: false, Trouble: ChargeTrouble.None or ChargeTrouble.TooFar } battery
        && battery.Charge <= LowOf(unit, battery, rules);

    /// <summary>How little charge sends <paramref name="unit"/> to a station: one that is hurt walks slowly and goes sooner. A bad mood doesn't count: when all of a Side go at once nobody works, and the mood gets worse.</summary>
    private int LowOf(UnitState unit, BatteryState battery, BatteriesRecord rules) => (int)(ShareOf(battery, rules.LowPerMille) / HurtPaceOf(unit));

    /// <summary>How little charge makes <paramref name="unit"/> leave a load, a Cart or a wheel for a station: whatever slows it, a bad mood as well, makes it go sooner, or it would be flat on the way.</summary>
    private int UrgentOf(UnitState unit, BatteryState battery, BatteriesRecord rules) => (int)(ShareOf(battery, rules.UrgentPerMille) / WalkShareOf(unit));

    private static int ShareOf(BatteryState battery, int perMille) => (int)((long)battery.Full * perMille / 1000);

    /// <summary>True for one that would leave a load, a Cart on the road or a wheel others turn with it.</summary>
    private bool HasHandsFull(UnitState unit) => (unit.Gathering is { HasCargo: true } && !WaitsForRoom(unit)) || unit.Stolen != null
        || _fleet?.CartOf(unit.Id) is { IsHarnessed: true, IsOnRoad: true } || (_wheelJobs.Count > 0 && !WheelOf(unit.Id).IsNone);

    /// <summary>One tick of a Unit that charges, or may have to.</summary>
    private void TickCharging(UnitState unit)
    {
        if (unit.Battery is not BatteryState battery || Mode.Batteries is not BatteriesRecord rules)
        {
            return;
        }

        switch (battery.Phase)
        {
            case ChargePhase.None when unit.Refuge is { Building.IsNone: false }: break; // Inside it uses nothing.
            case ChargePhase.None: LookAfterBattery(unit, battery, rules); break;
            case ChargePhase.Going: TickGoing(unit, battery, rules); break;
            case ChargePhase.Waiting: TickWaiting(unit, battery, rules); break;
            case ChargePhase.PullingIn: TickPullingIn(unit, battery, rules); break;
            case ChargePhase.Charging: TickOnPad(unit, battery, rules); break;
            case ChargePhase.PullingOut: TickPullingOut(unit, battery, rules); break;
        }
    }

    private void LookAfterBattery(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (battery.Charge > LowOf(unit, battery, rules))
        {
            battery.Trouble = ChargeTrouble.None;
            battery.HasWarned = false;
            battery.GoesOn = battery.GoesOn && !IsUnitIdle(unit.Id);
            return;
        }

        if (battery.GoesOn)
        {
            // Only until its job is done.
            battery.GoesOn = !IsUnitIdle(unit.Id);
        }
        else if (!battery.AutoCharge)
        {
            Report(unit, battery, ChargeTrouble.StaysOut);
        }
        else if (_tick >= battery.LookAgainAt && _chargeLooksLeft > 0
            && (battery.Charge <= UrgentOf(unit, battery, rules) || !HasHandsFull(unit)))
        {
            _chargeLooksLeft--;
            TryGoToCharge(unit, battery, rules, EntityId.None);
        }
    }

    /// <summary>Sends <paramref name="unit"/> to charge at <paramref name="station"/>, or where it is done soonest without one; false when it stays, and why in its <see cref="BatteryState.Trouble"/>.</summary>
    private bool TryGoToCharge(UnitState unit, BatteryState battery, BatteriesRecord rules, EntityId station)
    {
        ChargeTrouble trouble = FindStation(unit, battery, rules, station, out BuildingState? found, out Vector3 point, out Vector3[]? path);
        Report(unit, battery, trouble);
        battery.LookAgainAt = _tick + (long)(rules.LookSeconds * TickRate.TicksPerSecond);
        if (found == null)
        {
            return false;
        }

        if (_fleet?.CartOf(unit.Id) is { IsHarnessed: true, IsOnRoad: true } cart)
        {
            // The Cart waits beside the road for the next one.
            PullOver(_fleet, cart);
        }

        RememberJob(unit, comesBack: true);
        battery.Phase = ChargePhase.Going;
        battery.Station = found.Id;
        unit.RepathCooldown = 0f;
        WalkPlanned(unit, point, path);
        return true;
    }

    /// <summary>Notes what keeps <paramref name="unit"/> from getting charged. Its Side hears of that once for each time its battery turns low.</summary>
    private void Report(UnitState unit, BatteryState battery, ChargeTrouble trouble)
    {
        battery.Trouble = trouble;
        if (trouble != ChargeTrouble.None && !battery.HasWarned)
        {
            battery.HasWarned = true;
            _tickEvents.Add(new BatteryLow(_tick, unit.Side, unit.Position, unit.Id, trouble));
        }
    }

    /// <summary>
    /// The station where <paramref name="unit"/> is charged soonest, by the way there and by how many are before it; <paramref name="only"/>
    /// that one when it is given. One it can't get to before it is flat counts after all it can, however few wait there. One without power counts only when there is no other: at least nobody goes flat waiting beside it.
    /// </summary>
    private ChargeTrouble FindStation(UnitState unit, BatteryState battery, BatteriesRecord rules, EntityId only, out BuildingState? found, out Vector3 point, out Vector3[]? path)
    {
        const float darkSeconds = 100000f;
        const float farSeconds = 10000f;
        (found, point, path) = (null, unit.Position, null);
        float speed = unit.Speed * OffRoadSpeedOf(unit.Side) * WalkShareOf(unit);
        float left = battery.SecondsLeft / (unit.Gathering is { HasCargo: true } ? rules.LoadFactor : 1);
        _chargers.Clear();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && (only.IsNone || building.Id == only) && ChargingOf(building) is ChargingRecord pads)
            {
                (int charging, int coming) = CountChargingAt(building);
                float wait = (charging + coming) / pads.Pads * pads.Seconds;
                float walk = DistanceToEdge(building, unit.Position) / speed;
                _chargers.Add((walk + wait + (walk > left ? farSeconds : 0f) + (ChargeShareOf(building) == 0 ? darkSeconds : 0f), building));
            }
        }

        if (_chargers.Count == 0)
        {
            return ChargeTrouble.NoStation;
        }

        _chargers.Sort(static (a, b) => a.Seconds != b.Seconds ? a.Seconds.CompareTo(b.Seconds) : a.Building.Id.CompareTo(b.Building.Id));
        float shortest = float.PositiveInfinity;
        for (int i = 0; i < _chargers.Count && i < rules.StationsTried; i++)
        {
            BuildingState building = _chargers[i].Building;
            if (!TryPlanWalkTo(unit, building, out Vector3 beside, out Vector3[]? way))
            {
                continue;
            }

            float seconds = way == null ? 0f : PathLength(unit.Position, way) / speed;
            if (seconds < shortest)
            {
                (found, point, path, shortest) = (building, beside, way, seconds);
            }

            if (seconds <= left)
            {
                (found, point, path) = (building, beside, way);
                return ChargeShareOf(building) == 0 ? ChargeTrouble.NoPower : ChargeTrouble.None;
            }
        }

        return found == null ? ChargeTrouble.NoWay : ChargeTrouble.TooFar;
    }

    /// <summary>A building where Units charge, and what it says about that.</summary>
    private readonly record struct Charger(BuildingState Building, ChargingRecord Pads);

    /// <summary>The station <paramref name="unit"/> goes to or stands at, while one can charge there. When it is gone, or has no power and another has, the Unit looks for another, once it is its turn; null until then too.</summary>
    private Charger? StationOf(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        Charger? station = _buildingsById.TryGetValue(battery.Station, out BuildingState? building) && building.IsOperational && ChargingOf(building) is ChargingRecord pads
            ? new Charger(building, pads)
            : null;
        if (station is Charger there && (ChargeShareOf(there.Building) > 0 || _tick < battery.LookAgainAt || _chargeLooksLeft <= 0))
        {
            return there;
        }

        if (_chargeLooksLeft <= 0)
        {
            // It is gone, for everybody who was there: they look one after the other.
            return null;
        }

        _chargeLooksLeft--;
        EntityId before = battery.Station;
        ChargeTrouble trouble = FindStation(unit, battery, rules, EntityId.None, out BuildingState? other, out _, out _);
        battery.LookAgainAt = _tick + (long)(rules.LookSeconds * TickRate.TicksPerSecond);
        battery.Trouble = trouble;
        if (station != null && (other == null || other.Id == before || trouble == ChargeTrouble.NoPower))
        {
            Report(unit, battery, ChargeTrouble.NoPower);
            return station;
        }

        StopCharging(unit);
        if (other != null)
        {
            battery.Phase = ChargePhase.Going;
            battery.Station = other.Id;
            unit.RepathCooldown = 0f;
        }

        return null;
    }

    private void TickGoing(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (StationOf(unit, battery, rules) is not Charger station)
        {
            return;
        }

        if (DistanceToEdge(station.Building, unit.Position) <= rules.StationReach)
        {
            if (FreePadAt(station) is int pad && FirstInLineAt(station.Building) == null)
            {
                TakePad(unit, battery, station, pad);
            }
            else
            {
                TakePlaceToWait(unit, battery, station.Building, rules);
            }
        }
        else if (!TryKeepWalkingTo(unit, station.Building))
        {
            StopCharging(unit);
            Report(unit, battery, ChargeTrouble.NoWay);
            battery.LookAgainAt = _tick + (long)(rules.LookSeconds * TickRate.TicksPerSecond);
        }
    }

    /// <summary>The first pad of <paramref name="station"/> that nobody has; null when all are taken.</summary>
    private int? FreePadAt(Charger station)
    {
        for (int pad = 0; pad < station.Pads.Pads; pad++)
        {
            if (!_units.Exists(unit => unit.Battery is BatteryState other && other.Pad == pad && other.Station == station.Building.Id && unit.IsAlive))
            {
                return pad;
            }
        }

        return null;
    }

    /// <summary>Whoever has waited longest at <paramref name="station"/>; null when nobody waits.</summary>
    private UnitState? FirstInLineAt(BuildingState station)
    {
        (UnitState? first, long since) = (null, long.MaxValue);
        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, Battery: { Phase: ChargePhase.Waiting } battery } && battery.Station == station.Id && battery.Since < since)
            {
                (first, since) = (unit, battery.Since);
            }
        }

        return first;
    }

    private void TakePlaceToWait(UnitState unit, BatteryState battery, BuildingState station, BatteriesRecord rules)
    {
        battery.Phase = ChargePhase.Waiting;
        battery.Since = _tick;
        int half = (int)(SimMath.Max(station.Footprint.X, station.Footprint.Y) * 0.5f);
        battery.Place = TryFindGroundOffRoad(unit, station.Position, half + rules.WaitFromCells, half + rules.WaitToCells, out Vector3 place) ? place : unit.Position;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
    }

    private void TickWaiting(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if ((_tick + unit.Id.Value) % WaitingLookTicks == 0)
        {
            if (StationOf(unit, battery, rules) is not Charger station)
            {
                return;
            }

            if (FreePadAt(station) is int pad && FirstInLineAt(station.Building) == unit)
            {
                TakePad(unit, battery, station, pad);
                return;
            }
        }

        if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f && battery.Place is Vector3 place && UnitMover.FlatDistance(unit.Position, place) > 0.6f)
        {
            unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (!unit.Mover.TryMoveTo(this, place, 0.2f, 0.5f))
            {
                battery.Place = unit.Position;
            }
        }
    }

    private void TakePad(UnitState unit, BatteryState battery, Charger station, int pad)
    {
        (BuildingState building, ChargingRecord charging) = station;
        float along = (pad - ((charging.Pads - 1) * 0.5f)) * charging.PadSpacing;
        Vector3 place = building.Position + new Vector3((float)SimMath.Cos(building.Yaw) * along, 0f, -(float)SimMath.Sin(building.Yaw) * along);
        battery.Phase = ChargePhase.PullingIn;
        battery.Pad = pad;
        battery.Place = charging.PadSpacing > 0f ? place with { Y = GroundHeightAt(place) } : null;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
    }

    private void TickPullingIn(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (battery is { IsOnPad: true, Place: Vector3 middle })
        {
            battery.Phase = SlideTo(unit, middle, rules) ? ChargePhase.Charging : ChargePhase.PullingIn;
            return;
        }

        if (StationOf(unit, battery, rules) is not Charger station)
        {
            return;
        }

        if (IsAtBuilding(unit, station.Building))
        {
            unit.Mover.Stop(this);
            battery.IsOnPad = battery.Place != null;
            battery.Phase = battery.IsOnPad ? ChargePhase.PullingIn : ChargePhase.Charging;
        }
        else if (!TryKeepWalkingTo(unit, station.Building))
        {
            StopCharging(unit);
        }
    }

    private void TickOnPad(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (StationOf(unit, battery, rules) is not Charger station)
        {
            return;
        }

        if (!battery.IsOnPad && !IsAtBuilding(unit, station.Building))
        {
            battery.Phase = ChargePhase.PullingIn;
            return;
        }

        int share = ChargeShareOf(station.Building);
        battery.Trouble = share == 0 ? ChargeTrouble.NoPower : ChargeTrouble.None;
        float ticks = station.Pads.Seconds * TickRate.TicksPerSecond;
        RationStepRecord rations = RationsOf(unit.Side);
        battery.Charge += (int)((long)battery.Full * share * rations.ChargePerMille / 1000 / (PowerState.Full * (long)SimMath.Max(1f, ticks)));
        if (battery.Charge < ShareOf(battery, rations.FullPerMille))
        {
            return;
        }

        battery.StandUp();
        battery.GoesOn = false;
        if (battery.IsOnPad && TrySampleNavMesh(unit.Position, SimMath.Max(station.Building.Footprint.X, station.Building.Footprint.Y), out Vector3 beside))
        {
            battery.Phase = ChargePhase.PullingOut;
            battery.Pad = -1;
            battery.Place = beside;
        }
        else
        {
            StopCharging(unit);
        }
    }

    private void TickPullingOut(UnitState unit, BatteryState battery, BatteriesRecord rules)
    {
        if (battery.Place is not Vector3 beside || SlideTo(unit, beside, rules))
        {
            battery.Leave();
        }
    }

    /// <summary>Has all who charge at <paramref name="station"/>, or wait there, go to where it was moved.</summary>
    private void FollowCharger(BuildingState station)
    {
        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, Battery: { IsCharging: true } battery } && battery.Station == station.Id)
            {
                StopCharging(unit);
                battery.Phase = ChargePhase.Going;
                battery.Station = station.Id;
                unit.RepathCooldown = 0f;
            }
        }
    }

    /// <summary><paramref name="unit"/> no longer charges or goes there: it stands on ground it can walk on, and its Order queue goes on.</summary>
    private void StopCharging(UnitState unit)
    {
        if (unit.Battery is not { IsCharging: true } battery)
        {
            return;
        }

        if (battery.IsOnPad && TrySampleNavMesh(unit.Position, 4f, out Vector3 ground))
        {
            unit.Position = ground with { Y = GroundHeightAt(ground) };
        }

        battery.Leave();
        unit.Mover.Stop(this);
    }
}
