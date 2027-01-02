using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Which Deposit a Worker of a Station goes to next. In open country it is the one nearest to the Worker. Pieces of a fill go ring by ring
/// around the Station instead, so that Workers take a wood back along its rim and dig no tunnel into it.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many pieces with a long way round a Worker compares before it takes the best of them. It bounds the search, and no tuning.</summary>
    private const int LongWaysCompared = 6;

    /// <summary>True when Workers of a Station whose middle is at <paramref name="station"/> go as far as <paramref name="deposit"/>.</summary>
    internal bool IsInStationReach(Vector3 station, DepositState deposit)
    {
        float reach = Definitions.Rules.StationReachTo(deposit.Fill);
        return FlatDistanceSquared(deposit.Position, station) <= reach * reach;
    }

    /// <summary>The Deposits that Workers of some Station with its middle at <paramref name="station"/> might go to, and a few further off, in entity-id order.</summary>
    internal IReadOnlyList<DepositState> DepositsRoundStation(Vector3 station) => _deposits.Near(station, _widestStationReach ??= WidestStationReach());

    private float? _widestStationReach;

    private float WidestStationReach()
    {
        float widest = Definitions.Rules.ResourceStationDepositRange;
        foreach (FillRecord fill in Environment.Fills)
        {
            widest = SimMath.Max(widest, Definitions.Rules.StationReachTo(fill));
        }

        return widest;
    }

    /// <summary>The Deposit within its reach that a Worker of <paramref name="station"/> goes to next, and the way there.</summary>
    /// <param name="felled">The piece of a fill the Worker was at with a load that isn't full; null for one that begins a new load.</param>
    private bool TryFindReachableDeposit(UnitState worker, BuildingState station, out EntityId chosen, out Vector3 point, out Vector3[]? path, DepositState? felled = null)
    {
        chosen = EntityId.None;
        point = Vector3.Zero;
        path = null;
        BuildingRecord record = Definitions.GetBuilding(station.Definition);
        float widest = Definitions.Rules.StationReachOf(record, Environment);
        List<DepositState> candidates = [];
        bool hasFill = false;
        foreach (DepositState deposit in _deposits.Near(station.Position, widest))
        {
            if (!deposit.IsLeftAlone && IsInStationReach(station.Position, deposit) && record.GathersAt(deposit.Good) && IsGatherableBy(worker.Side, deposit) && (!HasTimedGround || HasTimeAt(worker, deposit.Position)))
            {
                candidates.Add(deposit);
                hasFill |= deposit.Fill != null;
            }
        }

        int island = 0;
        if (hasFill)
        {
            SortFromTheRim(candidates, worker, station, felled);
            island = Pathfinder.IslandAt(worker.Position, ClosedTo(worker));
        }
        else
        {
            SortByWay(candidates, worker.Position);
        }

        float reach = InteractionReachOf(worker);
        float shortest = float.PositiveInfinity;
        int compared = 0;
        foreach (DepositState candidate in candidates)
        {
            if (!chosen.IsNone && (candidate.IsDepleted || compared == LongWaysCompared))
            {
                break;
            }

            if (!TryFindInteractionPoint(worker, candidate.Position, candidate.Footprint, reach, out Vector3 beside, out Vector3[]? way, island))
            {
                continue;
            }

            // What stands behind a wood is near, but the way there leads all round it.
            float detour = candidate.Fill == null ? 0f : PathLength(worker.Position, way!) - UnitMover.FlatDistance(worker.Position, candidate.Position);
            if (detour <= widest)
            {
                (chosen, point, path) = (candidate.Id, beside, way);
                return true;
            }

            compared++;
            if (detour < shortest)
            {
                shortest = detour;
                (chosen, point, path) = (candidate.Id, beside, way);
            }
        }

        return !chosen.IsNone;
    }

    /// <summary>The nearest to the Worker first. A stable sort, so equally near Deposits keep entity-id order. Empty ones come last, for those who can go on there.</summary>
    private static void SortByWay(List<DepositState> candidates, Vector3 from) => candidates.Sort((a, b) =>
    {
        if (a.IsDepleted != b.IsDepleted)
        {
            return a.IsDepleted ? 1 : -1;
        }

        int byDistance = SimMath.LengthSquared(a.Position - from).CompareTo(SimMath.LengthSquared(b.Position - from));
        return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
    });

    /// <summary>
    /// The rings around the Station from the inside out, each as wide as a piece, and in a ring the nearest to the Worker first. Pieces that others of its Side
    /// will use up come after those, and empty Deposits last. For a Worker that fills up its load, everything no further out than <paramref name="felled"/> is one ring.
    /// </summary>
    private void SortFromTheRim(List<DepositState> candidates, UnitState worker, BuildingState station, DepositState? felled)
    {
        Dictionary<EntityId, int> spokenFor = LoadsUnderWay(worker);
        bool takesYield = !Definitions.GetBuilding(station.Definition).GathersAroundDeposits;
        float inside = felled == null ? 0f : UnitMover.FlatDistance(felled.Position, station.Position);
        List<(DepositState Deposit, int Rank, int Ring, float Way)> order = new(candidates.Count);
        foreach (DepositState deposit in candidates)
        {
            bool isTaken = takesYield && spokenFor.TryGetValue(deposit.Id, out int loads) && loads >= deposit.RemainingYield;
            float beyond = SimMath.Max(0f, UnitMover.FlatDistance(deposit.Position, station.Position) - inside);
            order.Add((deposit, deposit.IsDepleted ? 2 : isTaken ? 1 : 0, (int)(beyond / deposit.Footprint.X), FlatDistanceSquared(deposit.Position, worker.Position)));
        }

        order.Sort(static (a, b) =>
            a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank)
            : a.Ring != b.Ring ? a.Ring.CompareTo(b.Ring)
            : a.Way != b.Way ? a.Way.CompareTo(b.Way)
            : a.Deposit.Id.CompareTo(b.Deposit.Id));
        candidates.Clear();
        foreach ((DepositState deposit, _, _, _) in order)
        {
            candidates.Add(deposit);
        }
    }

    /// <summary>What the other Workers of its Side still take from the Deposits they are at or on their way to, by Deposit.</summary>
    private Dictionary<EntityId, int> LoadsUnderWay(UnitState worker)
    {
        Dictionary<EntityId, int> loads = [];
        foreach (UnitState other in _units)
        {
            if (other.Side == worker.Side && other != worker && other.IsAlive && other.Gathering is { Phase: GatheringPhase.MovingToDeposit or GatheringPhase.Gathering, Pile.IsNone: true, Deposit.IsNone: false } job)
            {
                int load = LoadFrom(job.Station, Definitions.GetUnit(other.Definition).Gathering!) - job.CargoAmount;
                loads[job.Deposit] = loads.GetValueOrDefault(job.Deposit) + SimMath.Max(0, load);
            }
        }

        return loads;
    }

    /// <summary>Once <paramref name="felled"/> is gone, a piece of a fill, its Worker fills up its load at the next one rather than walk home with a scrap; false when it has to.</summary>
    private bool TryFillUpBeside(UnitState worker, DepositState felled)
    {
        if (felled.Fill == null || !_buildingsById.TryGetValue(worker.Gathering!.Station, out BuildingState? station)
            || !TryFindReachableDeposit(worker, station, out EntityId next, out Vector3 point, out Vector3[]? path, felled) || GetDeposit(next).IsDepleted)
        {
            return false;
        }

        GoToDeposit(worker, next, point, path);
        return true;
    }

    private void GoToDeposit(UnitState worker, EntityId deposit, Vector3 point, Vector3[]? path)
    {
        GatheringState job = worker.Gathering!;
        job.Deposit = deposit;
        job.Phase = GatheringPhase.MovingToDeposit;
        worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
    }
}
