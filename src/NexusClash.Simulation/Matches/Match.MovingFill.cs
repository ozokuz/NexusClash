using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The pieces of a fill that every Storm moves (<see cref="MovingFillRecord"/>, ADR 0057): what happens when one moves, what lies under it and when that is free again. Where each goes is in
/// Match.MovingFill.Places.cs. The way there is announced as the ring of a <see cref="ComingDeposit"/>, so everybody sees it with the Omen. A world without any holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private readonly List<MovingPiece> _movingPieces = [];

    /// <summary>The Deposits under those pieces, and those that wait until their place is free, in the order they were buried.</summary>
    private readonly List<EntityId> _buriedDeposits = [];

    /// <summary>The Storm whose moves were chosen last.</summary>
    private int _movedStorm;

    /// <summary>The cells of the Build grid under those pieces. They follow from them, so they aren't walked.</summary>
    private readonly HashSet<int> _buriedCells = [];

    private MovingFillRecord? MovingRules => Environment.MovingFill;

    private FillRecord? MovingFill => MovingRules is MovingFillRecord rules ? Environment.FindFill(rules.Fill) : null;

    /// <summary>Where each of the pieces that move lies, and what stands there.</summary>
    public IReadOnlyList<MovingPiece> MovingPieces => _movingPieces;

    /// <summary>The piece that lies on <paramref name="building"/>; null when none does.</summary>
    internal DepositState? PieceOver(BuildingState building)
    {
        foreach (MovingPiece piece in _movingPieces)
        {
            if (StandingPiece(piece) is DepositState standing && IsUnderRing(building, FootprintOf(standing)))
            {
                return standing;
            }
        }

        return null;
    }

    /// <summary>Lays one of the pieces that move at <paramref name="place"/>: how a test or a screenshot stages it.</summary>
    public MovingPiece StageMovingPiece(Vector3 place)
    {
        LayPiece(SnapRing(MovingFill!, place));
        Pathfinder.ApplyChanges();
        StopBuildingsOnClosedGround();
        return _movingPieces[^1];
    }

    private DepositState? StandingPiece(MovingPiece piece) => _deposits.TryGet(piece.Piece, out DepositState? standing) && !standing.IsDepleted ? standing : null;

    private bool IsBuriedAt(Vector3 place) => _buriedCells.Count > 0 && BuildGrid.TryCellAt(place, out int x, out int z) && _buriedCells.Contains((z * BuildGrid.CellsX) + x);

    /// <summary>True for a building under one of the pieces, or where one is about to come: nobody goes in any more.</summary>
    private bool IsBuried(BuildingState building) => _movingPieces.Count > 0 && building.IsAlive
        && (PieceOver(building) != null || _coming.Exists(coming => coming.Moves > 0 && IsDue(coming, 0) && IsUnderRing(building, RingOf(coming))));

    /// <summary>
    /// The piece of <paramref name="coming"/> goes where it was announced. What stands there is buried once everybody is out of it. It stays where it is if it would bury what stood there before its Side could know, or
    /// would shut somebody in by now.
    /// </summary>
    /// <returns>False while somebody is still in its way.</returns>
    private bool TryMovePiece(ComingDeposit coming)
    {
        NavFootprint ring = RingOf(coming);
        List<BuildingState> under = _buildings.FindAll(building => building.IsAlive && IsUnderRing(building, ring));
        if (under.Exists(building => building.Side == SideId.Neutral || IsHq(building) || (building.Id != coming.Hits && _spared.Contains(building.Id))))
        {
            return true;
        }

        foreach (BuildingState building in under)
        {
            foreach (UnitState unit in UnitsInsideOf(building.Id))
            {
                LeaveBuilding(unit, building);
            }
        }

        SiteArea area = new(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f, 0f);
        if (_units.Exists(unit => unit.IsAlive && !unit.IsAloft && !IsHarnessed(unit) && (IsUnder(unit, area) || (unit.Hero is { IsWall: true, Wall: NavFootprint wall } && Overlaps(wall, ring.Center, area.HalfX, area.HalfZ)))))
        {
            return false;
        }

        if (ShutsInUnderPiece(ring, []))
        {
            return true;
        }

        int index = coming.Moves - 1;
        if (StandingPiece(_movingPieces[index]) is DepositState old)
        {
            Extract(old, 1);
            Fog.DiscoverForAll(old);
        }

        PutPiece(index, coming.Place);
        foreach (BuildingState building in under)
        {
            _tickEvents.Add(new BuildingBuried(_tick, building.Side, building.Position, building.Id));
        }

        return true;
    }

    private void LayPiece(Vector3 place)
    {
        _movingPieces.Add(new MovingPiece(place, EntityId.None));
        PutPiece(_movingPieces.Count - 1, place);
    }

    /// <summary>Has piece number <paramref name="index"/> stand at <paramref name="place"/> and buries the Deposits under it.</summary>
    private void PutPiece(int index, Vector3 place)
    {
        FillRecord fill = MovingFill!;
        DepositState piece = CreateFill(fill, place with { Y = GroundHeightAt(place) }, fill.UsualDensity);
        _movingPieces[index] = new MovingPiece(place, piece.Id);

        // Before the match has its fog nobody knows of any.
        Fog?.DiscoverForAll(piece);
        NavFootprint ground = FootprintOf(piece);
        foreach (DepositState deposit in DepositsTouching(ground.Center, ground.Size.X * 0.5f, ground.Size.Y * 0.5f))
        {
            if (deposit == piece || deposit.IsBuried || !(deposit.HoldsSomething || deposit.IsStump) || !IsOver(ground, deposit))
            {
                continue;
            }

            bool stood = !deposit.IsDepleted;
            deposit.IsBuried = true;
            _buriedDeposits.Add(deposit.Id);
            if (stood)
            {
                _leaving.Add(deposit.Id);
            }
        }

        FindBuriedCells();
    }

    private static bool IsOver(NavFootprint ground, DepositState deposit) =>
        PlacementPreview.FootprintsOverlap(ground.Center, ground.Size.X * 0.5f, ground.Size.Y * 0.5f, deposit.Position, deposit.Footprint);

    /// <summary>
    /// Twice a second: what no piece lies on any more stands again as it was, once nobody is in its place. Where somebody has built on a part of it meanwhile, or it would shut somebody in who came there, it waits until
    /// that is no longer so.
    /// </summary>
    private void UncoverWhatIsFree()
    {
        if (_movingPieces.Count == 0 || _tick % (TickRate.TicksPerSecond / 2) != 0)
        {
            return;
        }

        FindBuriedCells();
        for (int i = 0; i < _buriedDeposits.Count; i++)
        {
            DepositState deposit = GetDeposit(_buriedDeposits[i]);
            NavFootprint place = FootprintOf(deposit);
            if (_movingPieces.Exists(piece => StandingPiece(piece) is DepositState standing && IsOver(FootprintOf(standing), deposit)))
            {
                continue;
            }

            if (deposit.HoldsSomething)
            {
                Vector2 half = place.Size * 0.5f;
                if (!HasDepositTurn)
                {
                    return;
                }

                if (HasRoadOn(place) || OverlapsBuilding(place.Center, half.X, half.Y, _ => true) || _stakes.Exists(stake => stake.Overlaps(place.Center, half.X, half.Y)) || HasPileOn(place) || IsAnybodyOn(place)
                    || (!IsInTheOpen(place) && (!MaySearchWays() || ShutsAnybodyIn(place))))
                {
                    continue;
                }
            }

            deposit.IsBuried = false;
            _buriedDeposits.RemoveAt(i--);
            if (deposit.HoldsSomething)
            {
                EnterNavmesh(deposit);
            }
        }
    }

    /// <summary>Notes what ground those pieces cover. Roads there are in nobody's way and no use to anybody: Carts look for another way.</summary>
    private void FindBuriedCells()
    {
        HashSet<int> cells = [];
        foreach (MovingPiece piece in _movingPieces)
        {
            if (StandingPiece(piece) is DepositState standing)
            {
                cells.UnionWith(RoadGround.CellsUnder(BuildGrid, FootprintOf(standing)));
            }
        }

        if (cells.SetEquals(_buriedCells))
        {
            return;
        }

        _buriedCells.Clear();
        _buriedCells.UnionWith(cells);
        _shutCells.Clear();
        _cartWays.Clear();
        StopCartsAtShutCells();
    }

    private void WalkMovingPieces(IStateWalker walker)
    {
        if (MovingRules == null)
        {
            return;
        }

        WalkList<MovingPiece>(walker, _movingPieces, piece => MovingPiece.Walk(walker, piece));
        SideWeather.WalkIds(walker, _buriedDeposits);
        walker.Walk(ref _movedStorm);
        if (walker.IsReading)
        {
            foreach (EntityId id in _buriedDeposits)
            {
                GetDeposit(id).IsBuried = true;
            }

            _buriedCells.Clear();
            foreach (MovingPiece piece in _movingPieces)
            {
                if (StandingPiece(piece) is DepositState standing)
                {
                    _buriedCells.UnionWith(RoadGround.CellsUnder(BuildGrid, FootprintOf(standing)));
                }
            }

            _shutCells.Clear();
            _cartWays.Clear();
            StopBuildingsOnClosedGround();
        }
    }
}
