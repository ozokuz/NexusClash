using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Matches;

/// <summary>Buildings that drive others beside them (<see cref="DriveRecord"/>): their lock, their pressure, and what goes wrong with either. Which buildings one drives is in <see cref="PowerNetwork"/>.</summary>
public sealed partial class Match
{
    internal DriveRecord? DriveOf(BuildingState building) => Definitions.GetBuilding(building.Definition).Power?.Drive;

    /// <summary>What turns <paramref name="building"/>; none for one that turns by itself or by fire. Worked out once, as neither it nor a Deposit ever moves.</summary>
    internal DriveSpot DriveSpotOf(BuildingState building) => DriveOf(building) is not { Spots.Count: > 0 } drive ? DriveSpot.None
        : building.KnowHow.Spot ??= DriveSpots.At(
            drive, Map?.Terrain, new NavFootprint(building.Position, building.Footprint), _deposits.Select(deposit => (deposit.Good, deposit.Position)), Settings.DepositFootprint);

    /// <summary>How fast a drive whose pressure is in the red makes everything go, itself too, in percent; 100 for any other.</summary>
    private int DrivePercentOf(BuildingState drive) => IsInTheRed(drive, out PressureRecord? pressure) ? pressure.SpeedPercent : 100;

    private float DriveFactorOf(BuildingState building) =>
        building.KnowHow.DrivenPercent > 0 ? building.KnowHow.DrivenPercent / 100f : building.KnowHow.PressureTicks > 0 ? DrivePercentOf(building) / 100f : 1f;

    internal bool IsInTheRed(BuildingState drive) => IsInTheRed(drive, out _);

    private bool IsInTheRed(BuildingState drive, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PressureRecord? pressure)
    {
        pressure = DriveOf(drive)?.Pressure;
        return pressure != null && drive.KnowHow.PressureTicks * 100L >= TicksOf(pressure.RiseSeconds) * pressure.RedPercent;
    }

    /// <summary>Where the needle of a drive with pressure stands, in percent of the gauge; null for one without.</summary>
    internal int? PressurePercentOf(BuildingState drive) =>
        DriveOf(drive)?.Pressure is PressureRecord pressure ? (int)(drive.KnowHow.PressureTicks * 100L / TicksOf(pressure.RiseSeconds)) : null;

    private OrderRejection SetDrive(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        DriveRecord? drive = DriveOf(building!);
        KnowHowState state = building!.KnowHow;
        bool isOn = order.Value != 0;
        bool isLock = order.Kind == MatchOrderKind.LockDrive;
        if (isLock ? drive?.Runaway == null : drive?.Pressure == null)
        {
            return OrderRejection.NothingToSet;
        }

        if ((isLock ? state.IsLocked : state.WantsRed) == isOn)
        {
            return OrderRejection.AlreadySet;
        }

        if (isLock)
        {
            state.IsLocked = isOn;
        }
        else
        {
            state.WantsRed = isOn;
        }

        return OrderRejection.None;
    }

    private void TickDrive(BuildingState building)
    {
        if (building.IsAlive && DriveOf(building) is DriveRecord drive)
        {
            TickRunaway(building, drive);
            TickPressure(building, drive);
        }
    }

    /// <summary>A drive left unlocked in a Storm shakes itself and its neighbours to pieces.</summary>
    private void TickRunaway(BuildingState building, DriveRecord drive)
    {
        KnowHowState state = building.KnowHow;
        if (drive.Runaway is not RunawayRecord wild || !building.IsStanding || state.IsLocked || _weather == null || !IsStormOn)
        {
            state.TicksWild = 0;
            return;
        }

        if (state.TicksWild++ == 0)
        {
            _tickEvents.Add(new DriveInDanger(_tick, building.Side, building.Position, building.Id, HasCracked: false));
        }

        if (state.TicksWild % TicksOf(wild.EverySeconds) == 0)
        {
            HurtAll([building.Id, .. NearEdgeOf(building, wild.Radius, sparesOwnTeam: false).Where(id => id != building.Id)], wild.Damage, building.Id, building.Side);
        }
    }

    private void TickPressure(BuildingState building, DriveRecord drive)
    {
        if (drive.Pressure is not PressureRecord pressure)
        {
            return;
        }

        KnowHowState state = building.KnowHow;
        if (state.TicksToBurst > 0)
        {
            if (--state.TicksToBurst == 0)
            {
                DealDamage(building.Id, building.Hp, building.Id, building.Side);
            }

            return;
        }

        // Without the red it settles in the middle of the green.
        long end = TicksOf(pressure.RiseSeconds);
        long wanted = !MakesPower(building) ? 0 : state.WantsRed ? end : end * pressure.RedPercent / 200;
        state.PressureTicks += state.PressureTicks < wanted ? 1 : state.PressureTicks > wanted ? -1 : 0;

        // It counts on through a rest: short trips into the red are no way around it.
        if (IsInTheRed(building) && ++state.TicksInRed >= TicksOf(60))
        {
            state.TicksInRed = 0;
            if (Random.Next(0, 1000) < pressure.CracksPerMille)
            {
                state.TicksToBurst = (int)TicksOf(pressure.CrackSeconds);
                _tickEvents.Add(new DriveInDanger(_tick, building.Side, building.Position, building.Id, HasCracked: true));
            }
        }
    }
}
