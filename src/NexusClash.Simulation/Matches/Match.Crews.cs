using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Crews: Units go into a building that takes a crew (see Match.UnitsInside.cs) and work there until
/// they are released or the building evacuates; who is inside sets how fast it works. The places go to the
/// nearest of the Units sent; one that finds no place when it arrives stays beside the building, Idle.
/// </summary>
public sealed partial class Match
{
    /// <summary>How fast <paramref name="building"/> works now, as a share of its own rate: what its crew and its power give times what cards, Heroes' abilities, its Crank, its neighbours and their smoke, a long shift, Tools, time in a Glade and a drive in the red do, less in the cold; not at all while a card stops it or it is frozen shut.</summary>
    internal float WorkSpeedOf(BuildingState building)
    {
        if (StopOn(building) != null || IsHeldUp(building) || building.KnowHow.RestsForPartner || !building.KnowHow.FaultAt.IsNone || (_ruins.Count > 0 && IsMadeInMould(building)))
        {
            return 0f;
        }

        float crew = WithPower(building, CrewSpeedOf(building)) * CardFactorOf(building) * WarmthFactorOf(building) * (HasItsLight(building) ? 1f : 0f);
        return crew > 0f ? crew * HeroWorkFactorOf(building) * CrankFactorOf(building) * NeighbourWorkFactorOf(building) * SmokeFactorOf(building) * WorkshopFactorOf(building) * HurryFactorOf(building) * DriveFactorOf(building) * MasterSpeedOf(building) : 0f;
    }

    /// <summary>
    /// The crew <paramref name="building"/> takes; null when it needs none for its Side's Faction. A neutral building has no Faction.
    /// Where buildings can be bought, one of another Faction keeps its crew: the buyer's own people stand in (<see cref="MatchDefinitions.CrewMemberOf"/>).
    /// </summary>
    internal CrewRecord? CrewOf(BuildingState building)
    {
        if (building.Side == SideId.Neutral)
        {
            return Definitions.GetBuilding(building.Definition).Crew;
        }

        FactionRecord faction = FactionOf(building.Side);
        bool isBought = AreBuildingsBought && building.Definition != faction.Hq && !faction.CanPlace(building.Definition);
        return isBought ? Definitions.GetBuilding(building.Definition).Crew : Definitions.CrewOf(faction, building.Definition);
    }

    /// <summary>How fast the crew of <paramref name="building"/> makes it work: 1 for one that takes none, and no less for one that runs by itself.</summary>
    private float CrewSpeedOf(BuildingState building)
    {
        if (CrewOf(building) is not CrewRecord crew)
        {
            return 1f;
        }

        if (_burdens.Count > 0 && CoatSpeedOf(building, crew) is > 0f and float alone)
        {
            return alone;
        }

        float speed = crew.EmptySpeed;
        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Inside == building.Id && unit.IsOfCrew && !IsRestingIn(building, unit) && !StartsLate(unit))
            {
                speed += (CrewMemberOf(building, unit.Definition)?.Speed ?? 0f) * HungerFactorOf(unit) * MoodSpeedOf(unit) / CrewTimesOf(building);
            }
        }

        return speed < 1f && RunsByItself(building) ? 1f : speed;
    }

    /// <summary>What a <paramref name="unit"/> does in the crew of <paramref name="building"/>; null when it can't join.</summary>
    internal CrewMemberRecord? CrewMemberOf(BuildingState building, DefinitionId unit) => CrewOf(building) == null
        ? null
        : Definitions.CrewMemberOf(FactionOf(building.Side), Definitions.GetBuilding(building.Definition), unit);

    private OrderOutcome SubmitCrew(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateCrewTarget(issuer, order.Target);
        }

        order = rejection == OrderRejection.None ? order with { Target = WhereCrewWorks(GetBuilding(order.Target)).Id } : order;
        if (rejection == OrderRejection.None && !order.IsQueued && GetBuilding(order.Target).IsClosedToUnits)
        {
            rejection = OrderRejection.CrewClosed;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        BuildingState building = GetBuilding(order.Target);
        int places = PlacesOf(building);
        int freeNow = places - _places.CrewOf(building.Id) - CountGoingToCrew(building.Id);
        SortByDistance(units, building);
        UnitTally tally = new(tag, order.Kind);
        RefuseWalls(units, tally);
        int sent = 0;
        foreach (UnitState unit in units)
        {
            // One with other Orders to do first may find that places have come free by then.
            bool joinsQueue = order.IsQueued && (HasCurrentOrder(unit) || unit.Queue.Count > 0);
            QueuedOrder entry = new(UnitOrderKind.Crew, building.Position, building.Id, ResolveMoveStoppingDistance(order.StoppingDistance));
            OrderRejection result = joinsQueue ? OrderRejections.From(QueueRejectionOf(unit, entry)) : CanCrew(unit.Definition, building);

            // One already on its way or out for a meal keeps its place, so sending it again never frees that for another.
            bool hasPlace = !joinsQueue && (unit.Crewing == building.Id || unit.NeedTrip?.Crew == building.Id);
            if (result == OrderRejection.None && !hasPlace && sent >= (joinsQueue ? places : freeNow))
            {
                result = OrderRejection.CrewFull;
            }

            if (result == OrderRejection.None && joinsQueue)
            {
                unit.Queue.Append(entry);
            }
            else if (result == OrderRejection.None)
            {
                result = StartCrew(unit, building.Id);
            }

            if (result == OrderRejection.None && !hasPlace)
            {
                sent++;
            }

            if (joinsQueue)
            {
                tally.Add(result);
            }
            else
            {
                AcceptReplacing(tally, unit, result);
            }
        }

        return tally.Outcome();
    }

    /// <summary>Lets the Units <paramref name="order"/> names out of its building, or everyone when it names none.</summary>
    private OrderOutcome SubmitReleaseCrew(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (RoomsFor(issuer, order.Target) > 0)
        {
            return CallGuestsOut(issuer, order, tag);
        }

        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        building = building != null ? WhereCrewWorks(building) : null;
        if (building != null && rejection == OrderRejection.None && Definitions.GetBuilding(building.Definition) is { Crew: null, HeroHome: null } && ShelterPlacesOf(building) == 0)
        {
            rejection = OrderRejection.TakesNoCrew;
        }

        if (building != null && rejection == OrderRejection.None && IsHatchShut(building))
        {
            rejection = OrderRejection.HatchShut;
        }

        if (building != null && rejection == OrderRejection.None && StopOn(building) != null)
        {
            rejection = OrderRejection.CrewHeld;
        }

        if (building == null || rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        HashSet<EntityId> named = [.. order.Units];
        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            // Guests of another Side stay: they go when their own Side calls them (Match.Lodgings.cs).
            bool isGuest = unit.Side != building.Side && unit.Refuge != null;
            if (!isGuest && !unit.IsPatient && (order.Units.Count == 0 || named.Remove(unit.Id)))
            {
                LeaveBuilding(unit, building);
                GoBackToWork(unit);
                tally.Accept();
            }
        }

        // One of them may be out for a meal: it eats that and doesn't come back in.
        foreach (UnitState unit in _units)
        {
            if (unit.NeedTrip is NeedTrip trip && trip.Crew == building.Id && (order.Units.Count == 0 || named.Remove(unit.Id)))
            {
                unit.NeedTrip = new NeedTrip(trip.At, trip.Need);
                tally.Accept();
            }
        }

        // Whoever is left in the set was not inside.
        for (int i = 0; i < named.Count; i++)
        {
            tally.Refuse(OrderRejection.NotInCrew);
        }

        OrderOutcome outcome = tally.Outcome();
        return outcome.Accepted == 0 && outcome.Refused == 0 ? OrderOutcome.Refuse(tag, order.Kind, OrderRejection.NotInCrew) : outcome;
    }

    /// <summary>Why nobody at all can crew building <paramref name="target"/>: it isn't the issuer's, takes no crew, or isn't finished.</summary>
    private OrderRejection ValidateCrewTarget(SideId issuer, EntityId target)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, target, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        if (CrewOf(building) == null && Definitions.GetBuilding(building.Definition).HeroHome == null)
        {
            return OrderRejection.TakesNoCrew;
        }

        return building.IsOperational ? OrderRejection.None : OrderRejection.NotOperational;
    }

    /// <summary>Whether a <paramref name="job"/> can join the crew of <paramref name="building"/>, or is the Hero whose building it is, places aside.</summary>
    private OrderRejection CanCrew(DefinitionId job, BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        return CrewMemberOf(building, job) != null || Definitions.IsHomeOf(record.HeroHome, job) ? OrderRejection.None : OrderRejection.CannotCrew;
    }

    private QueueRejection QueueRejectionOf(UnitState unit, QueuedOrder order) =>
        EndsWithLoopingOrder(unit.Id) ? QueueRejection.AfterLoopingOrder : CanQueue(unit.Id, order);

    /// <summary>Puts the Units nearest to <paramref name="building"/>'s edge first; equally near ones in entity-id order.</summary>
    private void SortByDistance(List<UnitState> units, BuildingState building) => units.Sort((a, b) =>
    {
        int byDistance = DistanceToEdge(building, a.Position).CompareTo(DistanceToEdge(building, b.Position));
        return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
    });

    /// <summary>How many Units are on their way to crew <paramref name="building"/>, those included who only went out for a meal. One that is hurt won't come.</summary>
    internal int CountGoingToCrew(EntityId building)
    {
        int count = 0;
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Hurt == null && (unit.Crewing == building || unit.NeedTrip?.Crew == building))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Gives <paramref name="unit"/> the Order to crew building <paramref name="target"/>, in place of its current one.</summary>
    private OrderRejection StartCrew(UnitState unit, EntityId target)
    {
        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || !building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        // It may have been told before the two were tied, or before they changed places.
        building = WhereCrewWorks(building);
        target = building.Id;
        OrderRejection rejection = CanCrew(unit.Definition, building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (IsUnhurtHero(unit))
        {
            return OrderRejection.HeroUnhurt;
        }

        if (!TryPlanWalkTo(unit, building, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        unit.Crewing = target;
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>One tick of a Crew Order outside the building: the walk there, then going in or, without a place, staying beside it.</summary>
    private void TickCrewOrder(UnitState unit)
    {
        if (!_buildingsById.TryGetValue(unit.Crewing, out BuildingState? building) || !building.IsAlive)
        {
            unit.Crewing = EntityId.None;
            unit.Mover.Stop(this);
            return;
        }

        if (!IsAtBuilding(unit, building))
        {
            if (!TryKeepWalkingTo(unit, building))
            {
                unit.Crewing = EntityId.None;
            }

            return;
        }

        unit.Crewing = EntityId.None;
        unit.Mover.Stop(this);
        if (HasFreePlace(building) && !IsUnhurtHero(unit))
        {
            HandInCargo(unit, building);
            EnterBuilding(unit, building);
        }
    }
}
