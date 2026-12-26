using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Things out of Glades that somebody carries in both arms (<see cref="BurdenRecord"/>). One is carried slowly, to the HQ of whoever has it or to another building, and lies where its carrier left it. At home it hatches, becomes a building, or
/// is used once by an Order.
/// </summary>
public sealed partial class Match
{
    /// <summary>All such things, in the order they came out.</summary>
    private readonly List<GladeBurden> _burdens = [];

    /// <summary>The kinds of such things asked for so far. They never change in a match, so this is no part of the state.</summary>
    private readonly Dictionary<DefinitionId, BurdenRecord> _burdenRecords = [];

    internal IReadOnlyList<GladeBurden> Burdens => _burdens;

    /// <summary>What <paramref name="unit"/> carries or comes for; null when it does something else.</summary>
    internal GladeBurden? BurdenOf(EntityId unit)
    {
        int index = _burdens.FindIndex(burden => burden.Carrier == unit);
        return index < 0 ? null : _burdens[index];
    }

    internal BurdenRecord BurdenRecordOf(DefinitionId kind)
    {
        // Every Unit asks in a Storm, and the catalogue is long.
        if (!_burdenRecords.TryGetValue(kind, out BurdenRecord? record))
        {
            record = GladeRules!.Catalogue.SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Burdens).First(burden => burden.Id == kind);
            _burdenRecords.Add(kind, record);
        }

        return record;
    }

    /// <summary>How much of its pace <paramref name="unit"/> has left with what it carries in both arms.</summary>
    private float BurdenPaceOf(UnitState unit) => _burdens.Count > 0 && BurdenOf(unit.Id) is { IsHeld: true } burden ? BurdenRecordOf(burden.Kind).PacePerMille / 1000f : 1f;

    /// <summary>The things lie in the Glade, and the crew that comes out takes one each: to its own HQ, or to that of <paramref name="to"/>.</summary>
    void IEventHost.HandOut(ContestResult result, BurdenRecord burden, int count, Whose to)
    {
        if (result.Glade is not GladeState glade || result.Winners.FirstOrDefault(SideId.Neutral) is not (not SideId.Neutral and SideId winner))
        {
            return;
        }

        Vector3 inside = PlaceInside(glade);
        BuildingState? target = SidesOf(result, to).Select(side => HomeOf(side, inside)).FirstOrDefault();
        for (int i = 0; i < count; i++)
        {
            GladeBurden handed = new(AllocateId(), burden.Id, glade.Id, winner, EntityId.None, IsHeld: false, BesideOthers(inside, i), target?.Id ?? EntityId.None, IsThere: false, 0);
            _burdens.Add(handed);
            if (GladeRules!.Survey != null && target != null)
            {
                // The cart that was there brings it home.
                Arrive(handed with { Position = ClosestEdgePoint(target.Position, target.Footprint, inside) }, target);
            }
        }
    }

    /// <summary>The finished HQ of <paramref name="side"/> nearest <paramref name="from"/>; null without one.</summary>
    private BuildingState? HomeOf(SideId side, Vector3 from) => _buildings.Where(building => building.Side == side && building.IsOperational && IsHq(building))
        .MinBy(building => (DistanceToEdge(building, from), building.Id.Value));

    private OrderOutcome SubmitCarryBurden(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        BuildingState? to = null;
        if (rejection == OrderRejection.None && index >= 0)
        {
            to = order.Value == 0 ? HomeOf(issuer, _burdens[index].Position) : _buildingsById.GetValueOrDefault(new EntityId(order.Value));
        }

        if (rejection == OrderRejection.None)
        {
            // A building the issuer never saw is refused like one that isn't there: the answer must not tell which it is.
            rejection = index < 0 || to == null || !to.IsAlive || !Fog.HasDiscovered(issuer, to.Id) || !KnowsOfBurden(issuer, _burdens[index]) ? OrderRejection.InvalidOrder
                : _burdens[index] is { IsHeld: true } held && !units.Exists(unit => unit.Id == held.Carrier) ? OrderRejection.BurdenTaken
                : _burdens[index].IsThere && SideOf(_burdens[index].To) != issuer && (RelicOf(_burdens[index]) == null || AreAllies(HostOf(_burdens[index]), issuer) || _burdens[index].LiftAt > 0) ? OrderRejection.BurdenTaken
                : !units.Exists(CanWorkAtGlade) ? OrderRejection.CannotWorkAtGlade
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        // One pair of arms is enough, and whoever has it already goes on.
        GladeBurden burden = _burdens[index];
        UnitState carrier = units.Find(unit => unit.Id == burden.Carrier) ?? units.Where(CanWorkAtGlade).MinBy(unit => (Vector3.DistanceSquared(unit.Position, burden.Position), unit.Id.Value))!;
        UnitTally tally = new(tag, order.Kind);
        tally.Add(TakeBurden(carrier, burden, to!));
        return tally.Outcome();
    }

    private OrderRejection TakeBurden(UnitState unit, GladeBurden burden, BuildingState to)
    {
        if (burden.Carrier != unit.Id)
        {
            NavFootprint ground = GroundOf(burden);
            if (!TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out _, out _))
            {
                return OrderRejection.DestinationUnreachable;
            }

            ClearOrders(unit);
            unit.Queue.Clear();
        }
        else
        {
            unit.Mover.Stop(this);
        }

        // Until somebody has taken it out of another Side's building it stays there and works.
        SetBurden(IsStealing(unit, burden) ? burden.LeftAlone() with { Carrier = unit.Id } : burden.LeftAlone() with { Carrier = unit.Id, IsHeld = burden.IsHeld && burden.Carrier == unit.Id, To = to.Id, IsThere = false, HatchesAt = 0, WrappedBy = SideId.Neutral });
        return OrderRejection.None;
    }

    private static NavFootprint GroundOf(GladeBurden burden) => new(burden.Position, new Vector2(0.4f));

    /// <summary>One tick of whoever carries such a thing: it gets it, and brings it where it goes.</summary>
    private void TickBurden(UnitState unit)
    {
        if (_burdens.Count == 0 || BurdenOf(unit.Id) is not GladeBurden burden)
        {
            return;
        }

        if (!_buildingsById.TryGetValue(burden.To, out BuildingState? to) || !to.IsAlive)
        {
            DropBurden(unit.Id);
            return;
        }

        if (!burden.IsHeld)
        {
            bool? isAt = StepTowards(unit, GroundOf(burden));
            if (isAt == null)
            {
                DropBurden(unit.Id);
            }
            else if (isAt == true && burden.IsBeingWrapped)
            {
                Wrap(unit, burden);
            }
            else if (isAt == true && TryLift(unit, burden))
            {
                NoteTakenFromGlade(unit);
                EntityId goal = IsStealing(unit, burden) ? HomeOf(unit.Side, unit.Position)?.Id ?? EntityId.None : burden.To;
                SetBurden(burden with { IsHeld = true, Side = unit.Side, Position = unit.Position, To = goal, IsThere = false, LiftAt = 0, WrappedBy = SideId.Neutral });
            }

            return;
        }

        burden = burden with { Position = unit.Position };
        SetBurden(burden);
        bool? isThere = StepTowards(unit, to.NavFootprint);
        if (isThere == null)
        {
            DropBurden(unit.Id);
        }
        else if (isThere == true)
        {
            Arrive(burden, to);
        }
    }

    private void Arrive(GladeBurden burden, BuildingState to)
    {
        BurdenRecord record = BurdenRecordOf(burden.Kind);
        burden = burden.LeftAlone() with { IsThere = true, Side = to.Side, To = to.Id, Since = _tick, WrappedBy = SideId.Neutral };
        if (record.Becomes is DefinitionId building && FindRoomNear(to.Position, Definitions.GetBuilding(building)) is BuildPlacement place)
        {
            _burdens.RemoveAll(each => each.Id == burden.Id);
            CreateBuilding(to.Side, Definitions.GetBuilding(building), place, underConstruction: false);
            return;
        }

        if (record.Hatches != null && burden.Side == SideOf(to.Id) && IsHq(to) && Mode.Weather != null)
        {
            long last = _burdens.Where(each => each.Side == to.Side && each.HatchesAt > 0).Select(each => each.HatchesAt).DefaultIfEmpty(_tick).Max();
            burden = burden with { HatchesAt = SimMath.Max(last, _tick) + ((long)record.HatchCycles * CycleTicks) };
        }

        SetBurden(burden);
    }

    /// <summary>Whoever carries something or comes for it does something else from now on: it lies where they are, or stays in the building it was not out of yet.</summary>
    private void DropBurden(EntityId unit)
    {
        if (_burdens.Count > 0 && BurdenOf(unit) is GladeBurden burden)
        {
            if (burden.IsHeld && !_unitsById[unit].IsAlive)
            {
                BreakLantern(burden, _unitsById[unit].Position);
            }

            SetBurden(burden.IsThere ? burden.LeftAlone() : burden.LeftAlone() with { To = EntityId.None, Position = burden.IsHeld ? _unitsById[unit].Position : burden.Position });
        }
    }

    private void SetBurden(GladeBurden burden)
    {
        int index = _burdens.FindIndex(each => each.Id == burden.Id);
        if (index >= 0)
        {
            _burdens[index] = burden;
        }
    }

    /// <summary>True when <paramref name="side"/> may know where <paramref name="burden"/> is: its Team has it, or sees the place. Where only carts go everybody knows.</summary>
    internal bool KnowsOfBurden(SideId side, GladeBurden burden) => GladeRules!.Survey != null || (RelicOf(burden) is RelicRecord relic && (relic.PowerOf<ShineForAll>() != null || IsToldOfRelics(side))) || AreAllies(side, burden.Side) || Fog.CellAt(side, burden.Position) == Simulation.Fog.VisibilityState.Visible;

    /// <summary>Uses what lies at the issuer's own building for the Goods it gives.</summary>
    private OrderOutcome SubmitUseBurden(SideId issuer, MatchOrder order, OrderTag tag)
    {
        int index = _burdens.FindIndex(burden => burden.Id == order.Target);
        if (index < 0 || !_burdens[index].IsThere || SideOf(_burdens[index].To) != issuer || BurdenRecordOf(_burdens[index].Kind) is not { Gives.Count: > 0 } record)
        {
            return OrderOutcome.Of(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        GiveAt(issuer, record.Gives, _burdens[index].Position);
        _burdens.RemoveAt(index);
        return OrderOutcome.Of(tag, order.Kind, OrderRejection.None);
    }

    /// <summary>Gives <paramref name="side"/> new Goods: on the ground at <paramref name="at"/> where Goods lie somewhere, else in its Stockpile.</summary>
    private void GiveAt(SideId side, GoodAmounts goods, Vector3 at)
    {
        if (_stores == null)
        {
            Goods.Deposit(side, GoodsContext.SideWide, goods);
        }
        else
        {
            _stores.Note(GoodsFlow.Deposited, goods);
            Spill(goods, at);
        }
    }

    /// <summary>What lies at a building that is gone lies on the ground, what is due hatches, and whoever stands there with nothing to do takes what still has to go somewhere.</summary>
    private void TickBurdens()
    {
        for (int i = _burdens.Count - 1; i >= 0; i--)
        {
            GladeBurden burden = _burdens[i];
            if (burden.IsThere && (!_buildingsById.TryGetValue(burden.To, out BuildingState? at) || !at.IsAlive))
            {
                _burdens[i] = burden.LeftAlone() with { IsThere = false, To = EntityId.None, HatchesAt = 0, IsForSale = false, WrappedBy = SideId.Neutral };
            }
            else if (burden.HatchesAt > 0 && _tick >= burden.HatchesAt)
            {
                _burdens.RemoveAt(i);
                SpawnBeside(_buildingsById[burden.To], BurdenRecordOf(burden.Kind).Hatches!.Value);
            }
            else if (burden is { Carrier.IsNone: true, IsThere: false, To.IsNone: false } && FindGlade(burden.Glade) is GladeState glade && _buildingsById.TryGetValue(burden.To, out BuildingState? to)
                && _units.Find(unit => unit.Side == burden.Side && unit.CanBeHit && CanWorkAtGlade(unit) && unit.Hurt == null && Vector3.Distance(unit.Position, glade.Position) <= glade.Screen.Cells * BuildGrid.CellSize && !HasCurrentOrder(unit)) is UnitState free)
            {
                TakeBurden(free, burden, to);
            }
        }
    }

    /// <summary>Free ground for <paramref name="building"/> as near as can be to <paramref name="spot"/>; null without any.</summary>
    private BuildPlacement? FindRoomNear(Vector3 spot, BuildingRecord building, int nearest = 3, int farthest = 14)
    {
        for (int ring = nearest; ring <= farthest; ring++)
        {
            for (int i = 0; i < SimMath.Max(1, ring * 4); i++)
            {
                BuildPlacement place = BuildGrid.Near(building, spot + (Direction(i * 2 * SimMath.Pi / SimMath.Max(1, ring * 4)) * ring));
                if (CheckPhysicalRoom(building, place, GroundCenterOf(building, place)) == PlacementRejection.None)
                {
                    return place;
                }
            }
        }

        return null;
    }
}
