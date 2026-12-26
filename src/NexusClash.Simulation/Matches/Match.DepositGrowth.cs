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
    /// <summary>What becomes of the Deposits of <paramref name="good"/> in this match: what the Good says, unless the Match mode or the Environment has them run out.</summary>
    public DepositKind DepositKindOf(DefinitionId good)
    {
        DepositKind kind = Definitions.GetGood(good).DepositKind;
        return Mode.DepositGrowth == null || (kind == DepositKind.Renewable && Environment.IsLifeless(good)) ? DepositKind.Finite : kind;
    }

    /// <summary>True where Deposits that come back are young at first (<see cref="DepositGrowthRecord.GrownShare"/>).</summary>
    internal bool DepositsGrowUp => Mode.DepositGrowth is { GrownShare: > 0f };

    /// <summary>A finished building that was only the work of planting makes way for what it planted, which starts as small as one that comes back.</summary>
    private void TakeRoot(BuildingState planting)
    {
        if (planting.IsUnderConstruction || !planting.IsAlive || Definitions.GetBuilding(planting.Definition).Plants is not PlantingRecord plants)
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

    /// <summary>In entity-id order, lets every Deposit grow and those that can come back. Their footprints join the tick's navmesh batch.</summary>
    private void TickDeposits()
    {
        if (Mode.DepositGrowth is not DepositGrowthRecord growth || _outcome.IsOver)
        {
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            if (deposit.Tick(growth, TickRate.TickSeconds) && IsPlaceFree(deposit.Position))
            {
                deposit.Return(growth, Definitions.GetGood(deposit.Good).GrowsUp && DepositsGrowUp ? DepositYouth.Regrown : DepositYouth.None);
                Pathfinder.SetFootprint(deposit.Id, FootprintOf(deposit));
            }
        }
    }

    /// <summary>
    /// True when nothing is in the place of the empty Deposit at <paramref name="position"/>, or of one that is still buried, with the room around it that placement
    /// leaves around a Deposit: no building or Construction site, no road, no stake, no Unit of any Side and no Hero standing as a wall. In a mode with
    /// Claims it must also leave a way between the HQs, as every building there must.
    /// </summary>
    private bool IsPlaceFree(Vector3 position)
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

        // Searching the ways takes a while, so one that waits for a way looks once a second.
        return !WaysStayOpen || (_tick % TickRate.TicksPerSecond == 0 && KeepsWaysOpen(new NavFootprint(position, Settings.DepositFootprint), AllSolids(), _ => true));
    }
}
