using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Workers do at the edge of a Glade: open a lane, listen, or name what is inside. Where that costs a Good, one of them takes it out of the nearest building that has all of it and brings it in one go; what it carries when it
/// gets another Order or dies isn't lost.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far beyond its own reach a Worker still helps at the front of a lane, in metres: two behind the first can.</summary>
    private const float LaneReach = 2.5f;

    /// <summary>What Worker <paramref name="unit"/> does at a Glade; null when it does something else.</summary>
    internal GladeErrand? GladeErrandOf(EntityId unit)
    {
        int index = _gladeErrands.FindIndex(errand => errand.Unit == unit);
        return index < 0 ? null : _gladeErrands[index];
    }

    internal bool IsAtGlade(EntityId unit) => (_burdens.Count > 0 && BurdenOf(unit) != null) || (_gladeErrands.Count > 0 && GladeErrandOf(unit) != null) || (_surveys.Count > 0 && SurveyOf(unit) != null);

    private OrderOutcome SubmitOpenGlade(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        GladeState? glade = FindGlade(order.Target);
        int lane = -1;
        if (rejection == OrderRejection.None)
        {
            rejection = glade == null || GladeRules!.Survey != null || order.Value is not (1 or 3) || GladeRules.GetCover(glade.Cover).Find(order.Definition) is not GladeOpening opening ? OrderRejection.InvalidOrder
                : !units.Exists(CanWorkAtGlade) ? OrderRejection.CannotWorkAtGlade
                : FindLane(glade, issuer, opening, order.Point, order.Value, units[0].Position, out lane);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            tally.Add(SendToGlade(unit, new GladeErrand(unit.Id, unit.Side, glade!.Id, GladeErrandKind.Open, lane, 0, 0), GroundOf(glade, glade.Lanes[lane].Front!.Value)));
        }

        return tally.Outcome();
    }

    /// <summary>The number of the lane <paramref name="side"/> has at the edge nearest <paramref name="point"/>, or of a new one there.</summary>
    private OrderRejection FindLane(GladeState glade, SideId side, GladeOpening opening, Vector3 point, int width, Vector3 from, out int lane)
    {
        bool isFromInside = glade.Screen.CellAt(from) is >= 0 and int stand && glade.Screen.IsInside(stand);
        List<int> cells = opening.IsAtGate ? GateLane(glade, isFromInside) : LaneFrom(glade.Screen, isFromInside ? from : point, width);
        if (isFromInside && !opening.IsAtGate)
        {
            // Where the Cover closed behind somebody, they begin at their own end.
            cells.Reverse();
        }

        bool isFree = opening.Price == null || (opening.IsAtGate && isFromInside);
        lane = glade.Lanes.FindIndex(each => each.Side == side && each.Opening == opening.Id && each.Front is int front && cells.Contains(front) && cells.Count == each.Cells.Count - each.Next
            && ((!opening.IsAtGate && !isFromInside && !BeginsInside(glade, each)) || front == cells[0])); // From inside nobody gets to where those outside began.
        if (lane >= 0)
        {
            glade.Lanes[lane].IsPaid |= isFree;
            return OrderRejection.None;
        }

        if (cells.Count == 0)
        {
            return OrderRejection.NoCoverThere;
        }

        if (!isFree && opening.Price is GoodAmount price && SourceWith(side, price, from) == null)
        {
            return OrderRejection.NotEnoughGoods;
        }

        lane = glade.Lanes.Count;
        glade.Lanes.Add(new GladeLane(side, opening.Id, cells, isFree));
        return OrderRejection.None;
    }

    private static bool BeginsInside(GladeState glade, GladeLane lane) =>
        SimMath.DistanceSquared(glade.Screen.CenterOf(lane.Cells[0]), glade.Position) < SimMath.DistanceSquared(glade.Screen.CenterOf(lane.Cells[^1]), glade.Position);

    private OrderOutcome SubmitListen(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        GladeState? glade = FindGlade(order.Target);
        bool names = order.Value == 1;
        if (rejection == OrderRejection.None)
        {
            rejection = glade == null || order.Value is < 0 or > 1 || GladeRules!.Survey != null || (names ? GladeRules.NamePrice == null : GladeRules.ListenSeconds < 1) ? OrderRejection.InvalidOrder
                : !units.Exists(CanWorkAtGlade) ? OrderRejection.CannotWorkAtGlade
                : !CanHearMore(issuer, glade, names) ? OrderRejection.KnownAlready
                : names && SourceWith(issuer, GladeRules.NamePrice!.Value, units[0].Position) == null ? OrderRejection.NotEnoughGoods
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        // One pair of ears is enough.
        UnitTally tally = new(tag, order.Kind);
        UnitState nearest = units.Where(CanWorkAtGlade).MinBy(unit => (SimMath.DistanceSquared(unit.Position, glade!.Position), unit.Id.Value))!;
        tally.Add(SendToGlade(nearest, new GladeErrand(nearest.Id, nearest.Side, glade!.Id, names ? GladeErrandKind.Name : GladeErrandKind.Listen, -1, 0, 0), GroundOf(glade)));
        return tally.Outcome();
    }

    /// <summary>True while a Worker of <paramref name="side"/> learns something at the edge of <paramref name="glade"/>: the second sign, or all of it where they can read that or pay for it.</summary>
    private bool CanHearMore(SideId side, GladeState glade, bool names) => !KnowsContent(side, glade) && (names || !KnowsSign(side, glade) || HearsAllOfGlades(side));

    private static bool CanWorkAtGlade(UnitState unit) => unit.Gathering != null && unit.Hero == null;

    private OrderRejection SendToGlade(UnitState unit, GladeErrand errand, NavFootprint ground)
    {
        if (!CanWorkAtGlade(unit))
        {
            return OrderRejection.CannotWorkAtGlade;
        }

        // One that is sent again goes on with what it carries.
        if (GladeErrandOf(unit.Id) is GladeErrand before && before with { Load = 0, Work = 0 } == errand)
        {
            return OrderRejection.None;
        }

        if (!TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        // What it needs lies elsewhere: it gets that first.
        if (NeedOf(errand) is GoodAmount need && SourceWith(unit.Side, need, unit.Position) is BuildingState source
            && !TryFindInteractionPoint(unit, source.NavFootprint.Center, source.NavFootprint.Size, InteractionReachOf(unit), out point, out path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        _gladeErrands.Add(errand);
        _gladeErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>What the Worker of a new <paramref name="errand"/> has to bring; null when it can start with its hands, or somebody else brings it.</summary>
    private GoodAmount? NeedOf(GladeErrand errand)
    {
        if (errand.Kind != GladeErrandKind.Open)
        {
            return errand.Kind == GladeErrandKind.Name ? GladeRules!.NamePrice : null;
        }

        GladeState glade = FindGlade(errand.Glade)!;
        GladeLane lane = glade.Lanes[errand.Lane];
        return lane.IsPaid || _gladeErrands.Exists(each => each.Glade == glade.Id && each.Kind == GladeErrandKind.Open && each.Lane == errand.Lane)
            ? null : GladeRules!.GetCover(glade.Cover).Find(lane.Opening)!.Price;
    }

    /// <summary>One tick of a Worker that is sent to a Glade: it fetches what is needed, walks on, and listens. Who works at a lane is counted there (<see cref="TickLanes"/>).</summary>
    private void TickGladeErrand(UnitState unit)
    {
        if (_gladeErrands.Count == 0 || GladeErrandOf(unit.Id) is not GladeErrand errand || FindGlade(errand.Glade) is not GladeState glade)
        {
            return;
        }

        if (errand.Kind == GladeErrandKind.Shut)
        {
            TickShutting(unit, errand, glade);
            return;
        }

        if (errand.Kind == GladeErrandKind.Force)
        {
            TickForceErrand(unit, errand, glade);
            return;
        }

        if (errand.Kind == GladeErrandKind.Called)
        {
            TickCalled(unit, glade);
            return;
        }

        if (errand.Kind != GladeErrandKind.Open)
        {
            TickListening(unit, errand, glade);
            return;
        }

        GladeLane lane = glade.Lanes[errand.Lane];
        if (lane.Front is not int front || lane.GoesOnAlone)
        {
            FinishGladeErrand(unit);
            return;
        }

        if (!lane.IsPaid && GladeRules!.GetCover(glade.Cover).Find(lane.Opening)!.Price is GoodAmount price && _gladeErrands.Find(each => each.Glade == glade.Id && each.Kind == GladeErrandKind.Open && each.Lane == errand.Lane).Unit == unit.Id)
        {
            if (!FetchForGlade(unit, errand, price))
            {
                return;
            }

            errand = GladeErrandOf(unit.Id)!.Value;
            if (StepTowards(unit, GroundOf(glade, front)) is not bool isThere)
            {
                FinishGladeErrand(unit);
            }
            else if (isThere)
            {
                lane.IsPaid = true;
                NoteUsedFromHand(price);
                SetGladeErrand(errand with { Load = 0 });
            }

            return;
        }

        // Behind the first one there may be no room to get right to the front.
        if (!IsAtGround(unit, GroundOf(glade, front), unit.Mover.IsMoving ? 0f : LaneReach) && StepTowards(unit, GroundOf(glade, front)) == null)
        {
            FinishGladeErrand(unit);
        }
    }

    private void TickListening(UnitState unit, GladeErrand errand, GladeState glade)
    {
        bool names = errand.Kind == GladeErrandKind.Name;
        if (!CanHearMore(unit.Side, glade, names))
        {
            FinishGladeErrand(unit);
            return;
        }

        if (names && !FetchForGlade(unit, errand, GladeRules!.NamePrice!.Value))
        {
            return;
        }

        if (StepTowards(unit, GroundOf(glade)) is not bool isThere)
        {
            FinishGladeErrand(unit);
            return;
        }

        if (!isThere)
        {
            return;
        }

        errand = GladeErrandOf(unit.Id)!.Value;
        if (names)
        {
            SetGladeErrand(errand with { Load = 0 });
            NoteUsedFromHand(GladeRules!.NamePrice!.Value);
            glade.NoteNamed(unit.Side);
            FinishGladeErrand(unit);
        }
        else if (errand.Work + 1 < TicksOf(GladeRules!.ListenSeconds))
        {
            SetGladeErrand(errand with { Work = errand.Work + 1 });
        }
        else
        {
            glade.NoteHeard(unit.Side);
            if (HearsAllOfGlades(unit.Side))
            {
                glade.NoteNamed(unit.Side);
            }

            FinishGladeErrand(unit);
        }
    }

    /// <summary>True once <paramref name="unit"/> has <paramref name="price"/> with it; until then it goes and gets it, and gives up when there is none.</summary>
    private bool FetchForGlade(UnitState unit, GladeErrand errand, GoodAmount price)
    {
        if (errand.Load > 0)
        {
            return true;
        }

        if (SourceWith(unit.Side, price, unit.Position) is not BuildingState source || StepTowards(unit, source.NavFootprint) is not bool isThere)
        {
            FinishGladeErrand(unit);
            return false;
        }

        if (isThere && TryTakeInHand(unit.Side, AtBuilding(source), price))
        {
            SetGladeErrand(errand with { Load = price.Amount });
        }

        return false;
    }

    private static GoodsContext AtBuilding(BuildingState building) => new(building.Id, building.Position) { Reach = GoodsReach.Building };

    /// <summary>The finished building of <paramref name="side"/> nearest <paramref name="from"/> that has all of <paramref name="price"/>; null without one.</summary>
    private BuildingState? SourceWith(SideId side, GoodAmount price, Vector3 from)
    {
        BuildingState? nearest = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsOperational && (nearest == null || DistanceToEdge(building, from) < DistanceToEdge(nearest, from))
                && Goods.Available(side, AtBuilding(building), price.Good) >= price.Amount)
            {
                nearest = building;
            }
        }

        return nearest;
    }

    private bool IsAtGround(UnitState unit, NavFootprint ground, float beyond = 0f) => IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), InteractionReachOf(unit) + beyond);

    /// <summary>True once <paramref name="unit"/> stands at <paramref name="ground"/>, false while it walks there, and null when there is no way.</summary>
    private bool? StepTowards(UnitState unit, NavFootprint ground)
    {
        if (IsAtGround(unit, ground))
        {
            unit.Mover.Stop(this);
            unit.RepathCooldown = 0f;
            return true;
        }

        if (unit.Mover.IsMoving || unit.RepathCooldown > 0f)
        {
            return false;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (!TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            return null;
        }

        WalkPlanned(unit, point, path);
        return false;
    }

    /// <summary>What a Worker that is called away from <paramref name="errand"/> remembers of it.</summary>
    private QueuedOrder? OrderOf(GladeErrand errand, Vector3 from, float stopping)
    {
        if (errand.Kind == GladeErrandKind.Called)
        {
            // Once it is away from there it knows better.
            return null;
        }

        GladeState glade = FindGlade(errand.Glade)!;
        if (errand.Kind == GladeErrandKind.Force)
        {
            return new QueuedOrder(UnitOrderKind.ForceGlade, from, glade.Id, stopping, ContentOf(glade).Choices[errand.Lane].Id);
        }

        return errand.Kind == GladeErrandKind.Shut ? new QueuedOrder(UnitOrderKind.ShutGladeGate, from, glade.Id, stopping)
            : errand.Kind != GladeErrandKind.Open
            ? new QueuedOrder(UnitOrderKind.ListenAtGlade, from, glade.Id, stopping, errand.Kind == GladeErrandKind.Name ? GladeRules!.NamePrice!.Value.Good : null)
            : new QueuedOrder(UnitOrderKind.OpenGlade, glade.Lanes[errand.Lane].Front is int front ? glade.Screen.CenterOf(front) : from, glade.Id, stopping, glade.Lanes[errand.Lane].Opening);
    }

    /// <summary>Sends <paramref name="unit"/> back to what it was called away from; false when that is done by now, or known.</summary>
    private bool GoOnAtGlade(UnitState unit, QueuedOrder order)
    {
        if (FindGlade(order.Target) is not GladeState glade)
        {
            return false;
        }

        if (order.Kind == UnitOrderKind.ShutGladeGate)
        {
            return SendToShut(unit, glade) == OrderRejection.None;
        }

        if (order.Kind == UnitOrderKind.ForceGlade)
        {
            return ContentOf(glade).Find(order.Definition) is GladeChoiceRecord choice && CanStillChoose(glade, choice.Id) && SendForce(unit, glade, ContentOf(glade).NumberOf(choice.Id)) == OrderRejection.None;
        }

        if (order.Kind == UnitOrderKind.ListenAtGlade)
        {
            GladeErrandKind kind = order.Definition == null ? GladeErrandKind.Listen : GladeErrandKind.Name;
            return !KnowsContent(unit.Side, glade) && (kind == GladeErrandKind.Name || !KnowsSign(unit.Side, glade))
                && SendToGlade(unit, new GladeErrand(unit.Id, unit.Side, glade.Id, kind, -1, 0, 0), GroundOf(glade)) == OrderRejection.None;
        }

        int lane = Enumerable.Range(0, glade.Lanes.Count).Where(i => glade.Lanes[i].Side == unit.Side && glade.Lanes[i].Opening == order.Definition && glade.Lanes[i] is { Front: not null, GoesOnAlone: false })
            .OrderBy(i => SimMath.DistanceSquared(glade.Screen.CenterOf(glade.Lanes[i].Front!.Value), order.Point)).ThenBy(i => i).FirstOrDefault(-1);
        return lane >= 0 && SendToGlade(unit, new GladeErrand(unit.Id, unit.Side, glade.Id, GladeErrandKind.Open, lane, 0, 0), GroundOf(glade, glade.Lanes[lane].Front!.Value)) == OrderRejection.None;
    }

    private void SetGladeErrand(GladeErrand errand) => _gladeErrands[_gladeErrands.FindIndex(each => each.Unit == errand.Unit)] = errand;

    /// <summary>Ends what <paramref name="unit"/> does at a Glade, as it does something else from now on. What it carries lies where it stands, or is back in the Stockpile.</summary>
    private void DropGladeErrand(EntityId unit)
    {
        if (_gladeErrands.Count == 0 || GladeErrandOf(unit) is not GladeErrand errand)
        {
            return;
        }

        _gladeErrands.Remove(errand);
        if (errand.Load > 0)
        {
            GiveBack(errand.Side, new GoodAmount(GoodOf(errand), errand.Load), _unitsById[unit].Position);
        }
    }

    /// <summary>Takes <paramref name="goods"/> for somebody who carries them: they are still in the match, and counted with who has them (<see cref="GoodsInHand"/>).</summary>
    private bool TryTakeInHand(SideId side, GoodsContext from, GoodAmount goods)
    {
        if (!Goods.TryCharge(side, from, goods.Good, goods.Amount))
        {
            return false;
        }

        _stores?.Note(GoodsFlow.Deposited, [goods]);
        return true;
    }

    private void NoteUsedFromHand(GoodAmount goods) => _stores?.Note(GoodsFlow.Used, [goods]);

    /// <summary>What Workers at Glades and Map events and Survey parties carry.</summary>
    private IEnumerable<GoodAmount> GoodsInHand() =>
        _gladeErrands.Where(errand => errand.Load > 0).Select(errand => new GoodAmount(GoodOf(errand), errand.Load)).Concat(_surveys.Select(party => new GoodAmount(party.Good, party.Load))).Concat(GoodsPutDown())
            .Concat(_stores == null ? [] : GoodsForEvents());

    private DefinitionId GoodOf(GladeErrand errand) => errand.Kind == GladeErrandKind.Name || FindGlade(errand.Glade) is not GladeState glade
        ? GladeRules!.NamePrice!.Value.Good
        : GladeRules!.GetCover(glade.Cover).Find(glade.Lanes[errand.Lane].Opening)!.Price!.Value.Good;

    /// <summary>Gives <paramref name="side"/> back what somebody carried: on the ground at <paramref name="at"/> where Goods lie somewhere, else in its Stockpile.</summary>
    private void GiveBack(SideId side, GoodAmount goods, Vector3 at)
    {
        if (_stores == null)
        {
            Goods.Deposit(side, GoodsContext.SideWide, goods.Good, goods.Amount);
        }
        else
        {
            Spill([goods], at);
        }
    }

    private void FinishGladeErrand(UnitState unit)
    {
        DropGladeErrand(unit.Id);
        unit.Mover.Stop(this);
    }

    /// <summary>Sides that are out go home from Glades.</summary>
    private void LeaveGlades(List<SideId> group)
    {
        foreach (EntityId id in _gladeErrands.Where(errand => group.Contains(errand.Side)).Select(errand => errand.Unit).Concat(_surveys.Where(party => group.Contains(party.Side)).Select(party => party.Unit))
            .Concat(_burdens.Where(burden => group.Contains(burden.Side) && !burden.Carrier.IsNone).Select(burden => burden.Carrier)).ToArray())
        {
            DropBurden(id);
            DropGladeErrand(id);
            DropSurvey(id);
            if (_unitsById.TryGetValue(id, out UnitState? unit))
            {
                unit.Mover.Stop(this);
            }
        }

        SettleGladesOf(group);
    }

    /// <summary>What <paramref name="group"/>, which was just bought or is out, put down comes back, and a Glade in which only one of them still had an answer left is over.</summary>
    private void SettleGladesOf(List<SideId> group)
    {
        foreach (GladeState glade in _glades)
        {
            // Nobody else may finish what such a Side began to pay for, and it can't own what that brings any more.
            ReturnPayments(glade, group);
            if (glade is { IsOver: false, Answers.Count: > 0 } && !ContentOf(glade).Choices.Any(choice => CanStillChoose(glade, choice.Id)))
            {
                EndGlade(glade);
            }
        }
    }

    private void DropGladeErrandsOfDead()
    {
        for (int i = _gladeErrands.Count - 1; i >= 0; i--)
        {
            EntityId id = _gladeErrands[i].Unit;
            if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive)
            {
                DropGladeErrand(id);
            }
        }

        for (int i = _surveys.Count - 1; i >= 0; i--)
        {
            EntityId id = _surveys[i].Unit;
            if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive)
            {
                DropSurvey(id);
            }
        }
    }
}
