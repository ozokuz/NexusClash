using System.Numerics;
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

    /// <summary>In entity-id order, lets every Deposit grow and those that can come back. Their footprints join the tick's navmesh batch.</summary>
    private void TickDeposits()
    {
        if (Mode.DepositGrowth is not DepositGrowthRecord growth || _outcome.IsOver)
        {
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            if (deposit.Tick(growth, TickRate.TickSeconds) && IsPlaceFree(deposit))
            {
                deposit.Return(growth);
                Pathfinder.SetFootprint(deposit.Id, FootprintOf(deposit));
            }
        }
    }

    /// <summary>
    /// True when nothing is in the place of the empty <paramref name="deposit"/>, with the room around it that placement
    /// leaves around a Deposit: no building or Construction site, no road, no stake, no Unit of any Side and no Hero standing as a wall. In a mode with
    /// Claims it must also leave a way between the HQs, as every building there must.
    /// </summary>
    private bool IsPlaceFree(DepositState deposit)
    {
        Vector2 half = Settings.DepositFootprint * 0.5f;
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        if (HasRoadOn(FootprintOf(deposit)) || OverlapsBuilding(deposit.Position, half.X + padding, half.Y + padding, _ => true)
            || _stakes.Exists(stake => stake.Overlaps(deposit.Position, half.X + padding, half.Y + padding)))
        {
            return false;
        }

        SiteArea area = new(deposit.Position, half.X, half.Y, Definitions.Rules.PlacementUnitClearancePadding);
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive
                && (area.DistanceTo(unit.Position) <= unit.Radius + area.Padding
                    || (unit.Hero is { IsWall: true, Wall: NavFootprint wall } && Overlaps(wall, deposit.Position, half.X, half.Y))))
            {
                return false;
            }
        }

        // Searching the ways takes a while, so one that waits for a way looks once a second.
        return !WaysStayOpen || (_tick % TickRate.TicksPerSecond == 0 && KeepsWaysOpen(FootprintOf(deposit), AllSolids(), _ => true));
    }
}
