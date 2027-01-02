using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Clearing ground: Units take away pieces of a fill for the ground they stand on. A Clear Order names one piece or an area, and a Construction site or a planned
/// road on pieces has its Workers clear them first (Match.SiteClearing.cs). Each Unit goes to the nearest piece it can walk to, so an area is cleared from its rim
/// inwards, and prefers one nobody is at. Those at one piece share the work. A Unit keeps the Goods it has a hand free for; the rest lies there where the
/// Match mode has Piles, and in some it brings home each load first (Match.ClearedLoads.cs). Orders go by what the Side knows, so that no answer tells what the fog hides. Without a fill nothing of this ever happens.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far, in metres, a Unit in a large area looks for its next piece before it asks for the rim of the whole area. It bounds the search, and no tuning.</summary>
    private const float ClearingNeighbourhood = 16f;

    /// <summary>How many Units choose their next piece in one tick; the others do it in the next. It bounds the search, and no tuning.</summary>
    private const int MostClearingChoices = 8;

    private readonly SortedDictionary<EntityId, ClearErrand> _clearErrands = [];

    /// <summary>The piece each Unit clears or walks to, whatever for.</summary>
    private readonly SortedDictionary<EntityId, EntityId> _clearing = [];

    /// <summary>The pieces at the rim of each area somebody chose from in this tick. Not state: every tick starts without any.</summary>
    private readonly Dictionary<(SideId Side, ClearArea Area), List<DepositState>> _rims = [];

    /// <summary>How many Units have chosen a piece in this tick. Not state either.</summary>
    private int _clearingChoices;

    /// <summary>True where pieces of a fill cover the land.</summary>
    internal bool HasFills => Environment.Fills.Count > 0;

    /// <summary>What <paramref name="unit"/> was told to clear; null when nothing.</summary>
    internal ClearErrand? ClearErrandOf(EntityId unit) => _clearErrands.TryGetValue(unit, out ClearErrand errand) ? errand : null;

    /// <summary>The piece <paramref name="unit"/> clears or walks to; null when it isn't at one.</summary>
    internal DepositState? PieceClearedBy(EntityId unit) =>
        _clearing.TryGetValue(unit, out EntityId piece) && _deposits.TryGet(piece, out DepositState? deposit) ? deposit : null;

    internal bool HasClearErrand(EntityId unit) => _clearErrands.ContainsKey(unit);

    private OrderOutcome SubmitClear(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        ClearErrand errand = new(order.Target, order.Target.IsNone ? order.Area : default, LooksAgain: false, WithCare: order.Kind == MatchOrderKind.TakeApart);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateClear(issuer, errand);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        ForgetClearingChoices();
        Dictionary<int, bool> canReach = [];
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, StartClearing(unit, errand, canReach));
        }

        ForgetClearingChoices();
        return tally.Outcome();
    }

    /// <summary>Whether <paramref name="side"/> knows of anything to clear there. A piece it remembers and that is gone counts: its Workers find that out.</summary>
    private OrderRejection ValidateClear(SideId side, ClearErrand errand)
    {
        if (!HasFills || errand.Area.Stroke is { IsValid: false })
        {
            return OrderRejection.InvalidOrder;
        }

        if (!errand.Target.IsNone)
        {
            return !_deposits.TryGet(errand.Target, out DepositState? piece) || !StandsFor(side, piece) ? OrderRejection.NothingToClear
                : errand.WithCare && !CanBeTakenApart(Environment, piece.Fill!) ? OrderRejection.NothingToTakeApart
                : MayTakeFrom(side, piece) ? OrderRejection.None : OrderRejection.BoughtByAnother;
        }

        if (errand.WithCare)
        {
            return OrderRejection.InvalidOrder;
        }

        Vector2 reach = errand.Area.Reach;
        foreach (DepositState deposit in _deposits.Near(errand.Area.Center, reach.X, reach.Y))
        {
            if (errand.Area.Contains(deposit.Position) && StandsFor(side, deposit))
            {
                return OrderRejection.None;
            }
        }

        return OrderRejection.NothingToClear;
    }

    /// <param name="canReach">Which parts of the navmesh lead to something there: a group asks once for each part it stands on.</param>
    private OrderRejection StartClearing(UnitState unit, ClearErrand errand, Dictionary<int, bool> canReach)
    {
        if (unit.Gathering == null && unit.Builder == null)
        {
            return OrderRejection.CannotBuild;
        }

        int island = Pathfinder.IslandAt(unit.Position, ClosedTo(unit));
        if (!canReach.TryGetValue(island, out bool isReachable))
        {
            isReachable = TryChoosePiece(unit, PiecesOf(unit.Side, errand), out _, out _, out _);
            canReach.Add(island, isReachable);
        }

        if (!isReachable)
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        unit.Mover.Stop(this);
        unit.RepathCooldown = 0f;
        _clearErrands[unit.Id] = errand;
        return OrderRejection.None;
    }

    private void DropClearing(EntityId unit)
    {
        _clearErrands.Remove(unit);
        _clearing.Remove(unit);
        _clearedLoads.Remove(unit);
    }

    /// <summary>To be called before the Units of a tick, and around an Order: what was found out before doesn't hold any more.</summary>
    private void ForgetClearingChoices()
    {
        _rims.Clear();
        _clearingChoices = 0;
    }

    /// <summary>One tick of a Unit with a Clear Order.</summary>
    private void TickClearErrand(UnitState unit)
    {
        if (_clearErrands.Count == 0 || !_clearErrands.TryGetValue(unit.Id, out ClearErrand errand))
        {
            return;
        }

        if (TickClearing(unit, () => PiecesOf(unit.Side, errand), piece => IsMeant(errand, piece) && StandsFor(unit.Side, piece), () => PiecesNear(unit, errand)))
        {
            if (errand.LooksAgain && _clearing.ContainsKey(unit.Id))
            {
                _clearErrands[unit.Id] = errand with { LooksAgain = false };
            }
        }
        else if (!errand.LooksAgain)
        {
            _clearErrands[unit.Id] = errand with { LooksAgain = true };
            unit.RepathCooldown = Definitions.Rules.ClearingLookAgainSeconds;
        }
        else
        {
            unit.Mover.Stop(this);
            BringLastLoad(unit);
            DropClearing(unit.Id);
            FetchWhatLiesThere(unit, errand);
        }
    }

    /// <summary>
    /// One tick of <paramref name="unit"/> at the pieces that <paramref name="isMeant"/> names: it works at the one it is at, walks there, or chooses the next of <paramref name="pieces"/>.
    /// False when there is none left that it can get to, and nobody else is about to open a way.
    /// </summary>
    /// <param name="nearby">Those of <paramref name="pieces"/> close to the Unit, where they are many: it takes one of them when it can.</param>
    private bool TickClearing(UnitState unit, System.Func<List<DepositState>> pieces, System.Predicate<DepositState> isMeant, System.Func<List<DepositState>>? nearby = null)
    {
        if (IsBringingClearedLoad(unit))
        {
            return true;
        }

        float reach = InteractionReachOf(unit);
        if (PieceClearedBy(unit.Id) is DepositState piece)
        {
            if (!isMeant(piece))
            {
                _clearing.Remove(unit.Id);
                unit.Mover.Stop(this);
            }
            else if (!piece.IsDepleted && BringsLoadBefore(unit, piece.Good))
            {
                return true;
            }
            else if (IsWithinReach(unit, ClosestEdgePoint(piece.Position, piece.Footprint, unit.Position), reach))
            {
                unit.Mover.Stop(this);
                if (piece.IsDepleted)
                {
                    // Its Team is about to see that somebody else took it.
                    return true;
                }

                Work(unit, piece);
                return true;
            }
            else if (unit.Mover.IsMoving && !unit.Mover.IsCutOff(this))
            {
                return true;
            }
        }

        if (unit.RepathCooldown > 0f || _clearingChoices >= MostClearingChoices)
        {
            return true;
        }

        // With its hands full it goes from here, not from the next piece.
        if (unit.Gathering?.CargoType is DefinitionId held && BringsLoadBefore(unit, held))
        {
            return true;
        }

        _clearingChoices++;
        DepositState? next = null;
        Vector3 point = unit.Position;
        Vector3[]? path = null;
        bool isClose = GoesBackToItsPiece(unit, isMeant, out next, out point, out path) || nearby != null && TryChoosePiece(unit, nearby(), out next, out point, out path) && (path == null || PathLength(unit.Position, path) <= ClearingNeighbourhood);
        if (isClose || TryChoosePiece(unit, pieces(), out next, out point, out path))
        {
            _clearing[unit.Id] = next!.Id;
            if (BringsLoadBefore(unit, next.Good))
            {
                return true;
            }

            unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (path != null)
            {
                unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            }

            return true;
        }

        _clearing.Remove(unit.Id);
        if (!IsWayAboutToOpen(unit, isMeant))
        {
            return false;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        return true;
    }

    /// <summary>True while another Unit of its Side clears one of the pieces that <paramref name="isMeant"/> names, or one that just fell near <paramref name="unit"/> still stands in the navmesh.</summary>
    private bool IsWayAboutToOpen(UnitState unit, System.Predicate<DepositState> isMeant)
    {
        foreach ((EntityId other, EntityId id) in _clearing)
        {
            if (other != unit.Id && _unitsById.TryGetValue(other, out UnitState? worker) && worker.Side == unit.Side && _deposits.TryGet(id, out DepositState? piece) && !piece.IsDepleted && isMeant(piece))
            {
                return true;
            }
        }

        return _leaving.Exists(id => _deposits.TryGet(id, out DepositState? fallen) && UnitMover.FlatDistance(fallen.Position, unit.Position) <= InteractionReachOf(unit) + fallen.Footprint.X);
    }

    /// <summary>One tick of work of <paramref name="unit"/> at <paramref name="piece"/>, and what comes out of that.</summary>
    private void Work(UnitState unit, DepositState piece)
    {
        bool withCare = WorksWithCare(unit.Id);
        if (!piece.Clear(TickRate.TickSeconds * WorkerSpeedOf(unit), withCare))
        {
            return;
        }

        bool isBrokenUp = piece.Fill!.Rough != null && !withCare;
        if (isBrokenUp)
        {
            // All of it is turned into the other Good at once, so it has to lie there before the piece falls.
            piece.PutLoose(SimMath.Min(1, piece.RemainingYield));
            NoteBrokenUp(piece);
            NoteTakenFromCame(piece, withCare: false);
        }

        int taken = Extract(piece, 1);
        NoteTaken(unit.Side, piece.Good, taken);
        if (isBrokenUp)
        {
            return;
        }

        if (taken > 0 && HasHandFreeFor(unit, piece.Good))
        {
            GatheringState hands = unit.Gathering!;
            hands.CargoType = piece.Good;
            hands.CargoAmount += taken;
            NoteGathered(piece.Good, taken);
            NoteLoadTaken(unit);
        }
        else
        {
            piece.PutLoose(taken);
        }

        if (piece.IsDepleted)
        {
            DropLoose(piece);
        }

        if (withCare)
        {
            NoteTakenApart(piece);
            NoteTakenFromCame(piece, withCare: true);
        }
    }

    /// <summary>True for a piece that can be taken apart with care for all of its own Good, or torn for a part of another: what comes to a world while a match runs is such.</summary>
    internal static bool CanBeTakenApart(EnvironmentRecord world, FillRecord fill) => world.ComingDeposits != null && fill.Rough != null;

    /// <summary>True for a Unit that takes its piece apart with care, for all of its own Good.</summary>
    private bool WorksWithCare(EntityId unit) => _clearErrands.TryGetValue(unit, out ClearErrand errand) && errand.WithCare;

    /// <summary>After it tore or took apart a Deposit that came, <paramref name="unit"/> carries what lies there home where nobody else would.</summary>
    private void FetchWhatLiesThere(UnitState unit, ClearErrand errand)
    {
        if (errand.Target.IsNone || ComingRules == null || unit.Queue.Count > 0 || !_deposits.TryGet(errand.Target, out DepositState? piece) || piece.Fill is not { Rough: RoughYieldRecord rough } fill)
        {
            return;
        }

        if (_piles.Find(pile => !pile.IsGone && (errand.WithCare ? IsFoundIn(fill, pile.Good) : pile.Good == rough.Good) && UnitMover.FlatDistance(pile.Position, piece.Position) <= piece.Footprint.X) is GroundPile pile)
        {
            GatherPile(unit.Id, pile.Id);
        }
    }

    private bool HasHandFreeFor(UnitState unit, DefinitionId good) =>
        unit.Gathering is GatheringState hands && Definitions.GetUnit(unit.Definition).Gathering is GatheringRecord record && (record.Gathers(good) || ComesHere(good))
        && (!hands.HasCargo || hands.CargoType == good) && hands.CargoAmount < LoadFrom(EntityId.None, record);

    /// <summary>What nobody took of a fallen <paramref name="piece"/> lies there in a Match mode that has Piles of it, and is lost in any other.</summary>
    private void DropLoose(DepositState piece)
    {
        if (piece.TakeLoose() is > 0 and int loose && Mode.ClearedGoodsSeconds > 0f)
        {
            (DefinitionId good, int amount) = piece.Fill?.Rough is RoughYieldRecord rough ? (rough.Good, rough.AmountOf(loose)) : (piece.Good, loose);
            DropPile(good, piece.Position, amount, Mode.ClearedGoodsSeconds);
        }
    }

    /// <summary>Takes away the pieces of a fill within <paramref name="reach"/> of <paramref name="center"/>, along X and Z, for a match that is staged. The navmesh follows within a few ticks.</summary>
    public void StageCleared(Vector3 center, Vector2 reach)
    {
        foreach (DepositState piece in _deposits.Touching(center, reach.X, reach.Y))
        {
            Vector2 apart = new(SimMath.Abs(piece.Position.X - center.X), SimMath.Abs(piece.Position.Z - center.Z));
            if (piece.CanBeCleared && !piece.IsDepleted && apart.X < reach.X + (piece.Footprint.X * 0.5f) && apart.Y < reach.Y + (piece.Footprint.Y * 0.5f))
            {
                Extract(piece, piece.RemainingYield);
            }
        }
    }

    /// <summary>True for a piece of a fill that stands as far as <paramref name="side"/> knows.</summary>
    internal bool StandsFor(SideId side, DepositState deposit)
    {
        if (!deposit.CanBeCleared || !Fog.Enabled)
        {
            return deposit.CanBeCleared && !deposit.IsDepleted;
        }

        return KnowsDeposit(side, deposit.Id) && !(deposit.IsDepleted && Fog.IsVisible(side, deposit.Position));
    }

    private static bool IsMeant(ClearErrand errand, DepositState piece) => errand.Target.IsNone ? errand.Area.Contains(piece.Position) : piece.Id == errand.Target;

    /// <summary>The pieces <paramref name="side"/> may choose from for <paramref name="errand"/>.</summary>
    private List<DepositState> PiecesOf(SideId side, ClearErrand errand)
    {
        if (!errand.Target.IsNone)
        {
            return _deposits.TryGet(errand.Target, out DepositState? piece) && StandsFor(side, piece) ? [piece] : [];
        }

        if (!_rims.TryGetValue((side, errand.Area), out List<DepositState>? rim))
        {
            rim = RimOf(side, errand.Area, errand.Area.Center, errand.Area.Reach);
            _rims.Add((side, errand.Area), rim);
        }

        return rim;
    }

    private List<DepositState> PiecesNear(UnitState unit, ClearErrand errand) =>
        errand.Target.IsNone && !_rims.ContainsKey((unit.Side, errand.Area)) ? RimOf(unit.Side, errand.Area, unit.Position, new Vector2(ClearingNeighbourhood)) : [];

    /// <summary>
    /// The pieces in <paramref name="area"/>, no further than <paramref name="reach"/> from <paramref name="place"/>, that stand as far as <paramref name="side"/> knows and have open ground beside them. Those that others shut in all round
    /// can't be reached, and in a wood they are most of them.
    /// </summary>
    private List<DepositState> RimOf(SideId side, ClearArea area, Vector3 place, Vector2 reach)
    {
        List<DepositState> meant = [];
        HashSet<int> covered = [];
        foreach (DepositState deposit in _deposits.Touching(place, reach.X + (2f * BuildGrid.CellSize), reach.Y + (2f * BuildGrid.CellSize)))
        {
            if (!deposit.IsDepleted || _leaving.Contains(deposit.Id))
            {
                covered.UnionWith(RoadGround.CellsUnder(BuildGrid, FootprintOf(deposit)));
            }

            if (SimMath.Abs(deposit.Position.X - place.X) <= reach.X && SimMath.Abs(deposit.Position.Z - place.Z) <= reach.Y && area.Contains(deposit.Position) && StandsFor(side, deposit) && MayTakeFrom(side, deposit))
            {
                meant.Add(deposit);
            }
        }

        meant.RemoveAll(piece => covered.IsSupersetOf(RoadGround.CellsUnder(BuildGrid, FootprintOf(piece), around: BuildGrid.CellSize)));
        return meant;
    }

    /// <summary>The one of <paramref name="pieces"/> that <paramref name="unit"/> goes to next, and the way there; no way when it is in reach.</summary>
    private bool TryChoosePiece(
        UnitState unit, List<DepositState> pieces, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DepositState? chosen, out Vector3 point, out Vector3[]? path)
    {
        (chosen, point, path) = (null, unit.Position, null);
        if (pieces.Count == 0)
        {
            return false;
        }

        List<(DepositState Piece, float Way)> order = new(pieces.Count);
        Dictionary<EntityId, int> busy = [];
        foreach ((EntityId other, EntityId piece) in _clearing)
        {
            if (other != unit.Id)
            {
                busy[piece] = busy.GetValueOrDefault(piece) + 1;
            }
        }

        foreach (DepositState piece in pieces)
        {
            order.Add((piece, UnitMover.FlatDistance(piece.Position, unit.Position) + (busy.GetValueOrDefault(piece.Id) * Definitions.Rules.ClearingMetersPerWorker)));
        }

        order.Sort(static (a, b) => a.Way != b.Way ? a.Way.CompareTo(b.Way) : a.Piece.Id.CompareTo(b.Piece.Id));
        int island = Pathfinder.IslandAt(unit.Position, ClosedTo(unit));
        float reach = InteractionReachOf(unit);
        float shortest = float.PositiveInfinity;
        int compared = 0;
        foreach ((DepositState piece, float way) in order)
        {
            if (way >= shortest || compared == LongWaysCompared)
            {
                break;
            }

            Vector3 beside = unit.Position;
            Vector3[]? walk = null;
            float length = busy.GetValueOrDefault(piece.Id) * Definitions.Rules.ClearingMetersPerWorker;
            if (!IsWithinReach(unit, ClosestEdgePoint(piece.Position, piece.Footprint, unit.Position), reach))
            {
                if (!TryFindInteractionPoint(unit, piece.Position, piece.Footprint, reach, out beside, out walk, island))
                {
                    continue;
                }

                length += PathLength(unit.Position, walk!);
            }

            compared++;
            if (length < shortest)
            {
                shortest = length;
                (chosen, point, path) = (piece, beside, walk);
            }
        }

        return chosen != null;
    }

    internal static void WalkArea(IStateWalker walker, ref ClearArea area)
    {
        (Vector3 center, float halfWidth, float halfDepth, int turn) = area;
        walker.Walk(ref center);
        walker.Walk(ref halfWidth);
        walker.Walk(ref halfDepth);
        walker.Walk(ref turn);
        bool isPainted = area.Stroke != null;
        walker.Walk(ref isPainted);
        area = new ClearArea(center, halfWidth, halfDepth, turn) { Stroke = isPainted ? ClearStroke.Walk(walker, area.Stroke) : null };
    }

    /// <summary>Who clears what, and which sites wait for their ground; only where the match has a fill.</summary>
    private void WalkClearing(IStateWalker walker)
    {
        if (!HasFills)
        {
            return;
        }

        WalkByUnit(walker, _clearErrands, errand => ClearErrand.Walk(walker, errand, HasCarefulWork));
        WalkByUnit(walker, _clearing, piece =>
        {
            int id = piece.Value;
            walker.Walk(ref id);
            return new EntityId(id);
        });
        WalkClearedLoads(walker);
        foreach (BuildingState building in _buildings)
        {
            bool waits = building.WaitsForGround;
            walker.Walk(ref waits);
            building.WaitsForGround = waits;
            List<EntityId> way = [.. building.Way];
            WalkList(walker, way, piece =>
            {
                int id = piece.Value;
                walker.Walk(ref id);
                return new EntityId(id);
            });
            building.Way = [.. way];
        }

        ForgetClearingChoices();
    }

    private static void WalkByUnit<T>(IStateWalker walker, SortedDictionary<EntityId, T> all, System.Func<T, T> walk)
        where T : struct
    {
        List<KeyValuePair<EntityId, T>> entries = [.. all];
        WalkList(walker, entries, entry =>
        {
            int unit = entry.Key.Value;
            walker.Walk(ref unit);
            return new KeyValuePair<EntityId, T>(new EntityId(unit), walk(entry.Value));
        });
        if (walker.IsReading)
        {
            all.Clear();
            foreach ((EntityId unit, T value) in entries)
            {
                all.Add(unit, value);
            }
        }
    }
}

/// <summary>What a Unit with a Clear Order was told to clear.</summary>
/// <param name="Target">One piece; none for an area.</param>
/// <param name="Area">The area, when there is no <paramref name="Target"/>.</param>
/// <param name="LooksAgain">True once it found nothing left, before it looks a last time.</param>
/// <param name="WithCare">True when it takes the one piece apart instead of tearing it: slower, and nothing is lost.</param>
internal readonly record struct ClearErrand(EntityId Target, ClearArea Area, bool LooksAgain, bool WithCare = false)
{
    public static ClearErrand Walk(IStateWalker walker, ClearErrand errand, bool hasCarefulWork)
    {
        int target = errand.Target.Value;
        walker.Walk(ref target);
        ClearArea area = errand.Area;
        Match.WalkArea(walker, ref area);
        bool looksAgain = errand.LooksAgain;
        walker.Walk(ref looksAgain);
        bool withCare = errand.WithCare;
        if (hasCarefulWork)
        {
            walker.Walk(ref withCare);
        }

        return new ClearErrand(new EntityId(target), area, looksAgain, withCare);
    }
}
