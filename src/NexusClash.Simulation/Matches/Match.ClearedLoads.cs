using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Clearing load by load, in a mode where cleared Goods are carried home (<see cref="MatchModeRecord.CarriesClearedGoods"/>). A Unit whose hands are full, or hold another Good than its piece
/// gives, brings that to the nearest building that takes it and comes back to its piece. The way there and the unloading are those of any gatherer. Where no such building can be reached it goes on
/// clearing and asks again from time to time. A site is built before the last load goes home.
/// </summary>
public sealed partial class Match
{
    /// <summary>How long a Unit that found no building for its load goes on before it asks again, in ticks. It bounds the search, and no tuning.</summary>
    private const int ClearedLoadRestTicks = 3 * TickRate.TicksPerSecond;

    /// <summary>The Units that clear where Goods are carried home, each with the tick from which it may look for a building again.</summary>
    private readonly SortedDictionary<EntityId, long> _clearedLoads = [];

    /// <summary>True where some pieces can be taken apart with care. Whoever does brings every load home in any Match mode.</summary>
    private bool HasCarefulWork => ComingRules != null;

    private bool BringsLoadsHome(EntityId unit) => Mode.CarriesClearedGoods || WorksWithCare(unit);

    /// <summary>True while <paramref name="unit"/> is away from its clearing with a load.</summary>
    internal bool IsBringingClearedLoad(UnitState unit) =>
        _clearedLoads.Count > 0 && unit.Gathering is { Phase: GatheringPhase.MovingToStation or GatheringPhase.Unloading } && _clearedLoads.ContainsKey(unit.Id);

    /// <summary>Whether <paramref name="unit"/> has to bring something home before it can take <paramref name="good"/>. It sets out, or waits for its turn to look for the way.</summary>
    private bool BringsLoadBefore(UnitState unit, DefinitionId good)
    {
        if (!BringsLoadsHome(unit.Id))
        {
            return false;
        }

        _clearedLoads.TryAdd(unit.Id, 0);
        if (unit.Gathering is not { HasCargo: true } hands || HasHandFreeFor(unit, good) || _clearedLoads[unit.Id] > _tick)
        {
            return false;
        }

        if (_clearingChoices >= MostClearingChoices)
        {
            return true;
        }

        _clearingChoices++;
        if (TryBringLoad(unit, hands))
        {
            return true;
        }

        _clearedLoads[unit.Id] = _tick + ClearedLoadRestTicks;
        return false;
    }

    private bool TryBringLoad(UnitState unit, GatheringState hands)
    {
        if (!TryFindClosestCargoStation(unit, hands.CargoType, out EntityId station, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        hands.IsOneTimeDelivery = true;
        hands.UnloadTimer = 0f;
        BeginStationTrip(unit, station, inReach, point, path);
        return true;
    }

    /// <summary>The piece <paramref name="unit"/> left with a load comes before any other, so that few are left half cleared.</summary>
    private bool GoesBackToItsPiece(UnitState unit, System.Predicate<DepositState> isMeant, out DepositState? piece, out Vector3 point, out Vector3[]? path)
    {
        (piece, point, path) = (null, unit.Position, null);
        return BringsLoadsHome(unit.Id) && PieceClearedBy(unit.Id) is DepositState own && isMeant(own) && TryChoosePiece(unit, [own], out piece, out point, out path);
    }

    /// <summary>The load is unloaded, or its building is gone: back to the clearing or the site, if there still is one.</summary>
    private void EndClearedLoadTrip(UnitState unit)
    {
        GatheringState hands = unit.Gathering!;
        hands.Station = EntityId.None;
        hands.IsOneTimeDelivery = false;
        hands.Phase = GatheringPhase.Idle;
        hands.UnloadTimer = 0f;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
        if (!HasClearErrand(unit.Id) && unit.Builder is not { ConstructionSite.IsNone: false })
        {
            BringLastLoad(unit);
        }
    }

    /// <summary>
    /// <paramref name="unit"/> has nothing left to clear or build and delivers what it holds, like on a Deliver Cargo Order. With more to clear or build after this it keeps it, as its hands may fill up there.
    /// </summary>
    private void BringLastLoad(UnitState unit)
    {
        if (_clearedLoads.Remove(unit.Id) && unit.Gathering is { HasCargo: true } hands && unit.Queue.Entries is not [{ Kind: UnitOrderKind.Clear or UnitOrderKind.TakeApart or UnitOrderKind.Build }, ..])
        {
            TryBringLoad(unit, hands);
        }
    }

    private void WalkClearedLoads(IStateWalker walker)
    {
        if (Mode.CarriesClearedGoods || HasCarefulWork)
        {
            WalkByUnit(walker, _clearedLoads, tick =>
            {
                long from = tick;
                walker.Walk(ref from);
                return from;
            });
        }
    }
}
