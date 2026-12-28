using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Deposits that give more over time, in the Match modes that have them. A Renewable one grows from the Yield that is left,
/// whoever took the rest. Emptied, it is gone like any other: nobody gathers at it or around it, and its place is free to walk
/// and build on. After a long while it comes back small, but only once no building, no stake and no Unit is in its place and it closes no way between HQs.
/// </summary>
public sealed partial class Match
{
    /// <summary>Those that may return in this tick. Only of use within it.</summary>
    private readonly List<DepositState> _dueDeposits = [];

    /// <summary>The tick <see cref="MaySearchWays"/> last said yes in. Not state: no tick starts with it.</summary>
    private long? _searchedWaysAt;

    /// <summary>What becomes of the Deposits of <paramref name="good"/> in this match: what the Good says, unless the Match mode or the Environment has them run out.</summary>
    public DepositKind DepositKindOf(DefinitionId good)
    {
        DepositKind kind = Definitions.GetGood(good).DepositKind;
        return Mode.DepositGrowth == null || (kind == DepositKind.Renewable && Environment.IsLifeless(good)) ? DepositKind.Finite : kind;
    }

    /// <summary>True where Deposits that come back are young at first (<see cref="DepositGrowthRecord.GrownShare"/>).</summary>
    internal bool DepositsGrowUp => Mode.DepositGrowth is { GrownShare: > 0f };

    /// <summary>A finished building that was only the work of planting makes way for what it planted, which starts as small as one that comes back. It stands on until that has its turn.</summary>
    private void TakeRoot(BuildingState planting)
    {
        if (planting.IsUnderConstruction || !planting.IsAlive || Definitions.GetBuilding(planting.Definition).Plants is not PlantingRecord plants || !HasDepositTurn)
        {
            return;
        }

        Remove(planting);
        DepositState deposit = CreateDeposit(plants.Good, planting.Position, (int)(DepositYieldOf(plants.Good) * plants.YieldShare));
        if (Mode.DepositGrowth is DepositGrowthRecord growth)
        {
            deposit.Return(growth, DepositsGrowUp ? DepositYouth.Planted : DepositYouth.None);
        }
    }

    private void WalkYouth(IStateWalker walker)
    {
        if (!DepositsGrowUp)
        {
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            int youth = (int)deposit.Youth;
            walker.Walk(ref youth);
            deposit.Youth = (DepositYouth)youth;
        }
    }

    /// <summary>In entity-id order, lets the Deposits grow that can, and those return that are due. Their footprints join the tick's navmesh batch, as far as it has turns left; the others stay due.</summary>
    private void TickDeposits()
    {
        if (Mode.DepositGrowth is not DepositGrowthRecord growth || _outcome.IsOver)
        {
            return;
        }

        _dueDeposits.Clear();
        _deposits.Grow(TickRate.TickSeconds, _dueDeposits);
        if (WaysStayOpen)
        {
            ReturnWhereWaysStayOpen(growth);
            return;
        }

        foreach (DepositState deposit in _dueDeposits)
        {
            if (HasDepositTurn && HasRoomForDeposit(deposit.Position))
            {
                Return(deposit, growth);
            }
        }
    }

    /// <summary>
    /// Lets those that are due return where they close no way between HQs. Once a second all of them look, and one that can be walked round returns then.
    /// Any other needs a search over the whole Map, and no tick has more than one: the first of them searches with that look, the next one a tick later, and so on.
    /// When more are due than one tick may put back, those that can be walked round don't wait for the next second either.
    /// Whose turn it is follows from the tick and from who waits, so there is no queue to keep.
    /// </summary>
    private void ReturnWhereWaysStayOpen(DepositGrowthRecord growth)
    {
        bool isLook = _tick % TickRate.TicksPerSecond == 0;
        if (!HasDepositTurn || _tick % TickRate.TicksPerSecond >= _dueDeposits.Count)
        {
            return;
        }

        List<DepositState> waiting = _dueDeposits.FindAll(deposit => HasRoomForDeposit(deposit.Position));
        List<DepositState> searching = waiting.FindAll(deposit => !CanWalkRound(FootprintOf(deposit)));
        int seconds = SimMath.Max(1, (searching.Count + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond);
        int turn = (int)(_tick % (seconds * TickRate.TicksPerSecond));
        DepositState? next = turn < searching.Count ? searching[turn] : null;
        if (!isLook && _dueDeposits.Count <= MostDepositTurns)
        {
            if (next != null && MaySearchWays() && KeepsWaysOpen(FootprintOf(next)))
            {
                Return(next, growth);
            }

            return;
        }

        foreach (DepositState deposit in waiting)
        {
            if (!HasDepositTurn)
            {
                return;
            }

            // Asked again: one that has just returned may stand beside it.
            if (CanWalkRound(FootprintOf(deposit)) || ((isLook ? next ?? deposit : next) == deposit && MaySearchWays() && KeepsWaysOpen(FootprintOf(deposit))))
            {
                Return(deposit, growth);
            }
        }
    }

    private void Return(DepositState deposit, DepositGrowthRecord growth)
    {
        deposit.Return(growth, Definitions.GetGood(deposit.Good).GrowsUp && DepositsGrowUp ? DepositYouth.Regrown : DepositYouth.None);
        EnterNavmesh(deposit);
    }

    /// <summary>True once in a tick: what waits for a way of its own accord shares one search, as each takes a while.</summary>
    private bool MaySearchWays()
    {
        bool may = _searchedWaysAt != _tick;
        _searchedWaysAt = _tick;
        return may;
    }

    /// <summary>
    /// True when nothing is in the place of the empty Deposit at <paramref name="position"/>, or of one that is still buried (<see cref="HasRoomForDeposit"/>). In a
    /// mode with Claims it must also leave a way between the HQs, as every building there must; one that waits for that looks once a second.
    /// </summary>
    private bool IsPlaceFree(Vector3 position)
    {
        if (!HasRoomForDeposit(position))
        {
            return false;
        }

        NavFootprint place = new(position, Settings.DepositFootprint);
        return !WaysStayOpen || (_tick % TickRate.TicksPerSecond == 0 && (CanWalkRound(place) || (MaySearchWays() && KeepsWaysOpen(place))));
    }

    /// <summary>
    /// True when nothing stands where a Deposit at <paramref name="position"/> would, with the room around it that placement leaves around a
    /// Deposit: no building or Construction site, no road, no stake, no Unit of any Side and no Hero standing as a wall.
    /// </summary>
    private bool HasRoomForDeposit(Vector3 position)
    {
        Vector2 half = Settings.DepositFootprint * 0.5f;
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        if (HasRoadOn(new NavFootprint(position, Settings.DepositFootprint)) || OverlapsBuilding(position, half.X + padding, half.Y + padding, _ => true)
            || _stakes.Exists(stake => stake.Overlaps(position, half.X + padding, half.Y + padding)))
        {
            return false;
        }

        SiteArea area = new(position, half.X, half.Y, Definitions.Rules.PlacementUnitClearancePadding);
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive
                && (area.DistanceTo(unit.Position) <= unit.Radius + area.Padding
                    || (unit.Hero is { IsWall: true, Wall: NavFootprint wall } && Overlaps(wall, position, half.X, half.Y))))
            {
                return false;
            }
        }

        return true;
    }
}
