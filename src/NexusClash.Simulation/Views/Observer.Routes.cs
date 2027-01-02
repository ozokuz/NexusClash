using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of where a Unit is going: the way it walks, its current Order and those queued.</summary>
public static partial class Observer
{
    private static bool IsTeam(Match match, SideId? viewer, SideId owner) =>
        viewer == null || match.AreAllies(viewer.Value, owner);

    private static RouteView RouteOf(Match match, UnitState unit, SideId? viewer)
    {
        Vector3? destination = unit.Mover.IsMoving ? unit.Mover.Destination : null;
        List<RoutePoint> queued = new(unit.Queue.Count);
        foreach (QueuedOrder order in unit.Queue.Entries)
        {
            Vector3 point = TryLocate(match, order.Target, viewer, out Vector3 at) ? at : order.Point;
            queued.Add(new RoutePoint(KindOf(order.Kind), point));
        }

        return new RouteView(CurrentOf(match, unit, destination, viewer), destination, [.. unit.Mover.RemainingPath], [.. queued]);
    }

    private static MatchOrderKind KindOf(UnitOrderKind kind) => kind switch
    {
        UnitOrderKind.DeliverToEvent => MatchOrderKind.DeliverToEvent,
        UnitOrderKind.AttendEvent => MatchOrderKind.AttendEvent,
        UnitOrderKind.FetchFromEvent => MatchOrderKind.FetchFromEvent,
        UnitOrderKind.SendEnvoy => MatchOrderKind.SendEnvoy,
        UnitOrderKind.TakeApart => MatchOrderKind.TakeApart,
        _ => (MatchOrderKind)kind,
    };

    /// <summary>The current Order's kind and point: its target, its Attack-move point, or where it walks.</summary>
    private static RoutePoint? CurrentOf(Match match, UnitState unit, Vector3? destination, SideId? viewer)
    {
        EntityId target = EntityId.None;
        MatchOrderKind kind = MatchOrderKind.Move;
        if (unit.Escort is { IsUnderWay: true } escort)
        {
            return new RoutePoint(MatchOrderKind.AttackMove, escort.Point);
        }

        if ((BatteryPointOf(match, unit, viewer) ?? AirPointOf(match, unit, viewer)) is RoutePoint atBattery)
        {
            return atBattery;
        }

        if (StakePointOf(match, unit) is RoutePoint atStake)
        {
            return atStake;
        }

        if (!match.IsBringingClearedLoad(unit) && match.ClearErrandOf(unit.Id) is ClearErrand clear)
        {
            return new RoutePoint(clear.WithCare ? MatchOrderKind.TakeApart : MatchOrderKind.Clear, match.PieceClearedBy(unit.Id)?.Position ?? (clear.Target.IsNone ? clear.Area.Center : unit.Position));
        }

        if (match.Roads is RoadNetwork roads && match.RoadWorkOf(unit.Id) is int cell)
        {
            return new RoutePoint(MatchOrderKind.WorkOnRoads, roads.CenterOf(cell));
        }

        if (match.WheelOf(unit.Id) is { IsNone: false } wheel && match.TryGetBuilding(wheel, out BuildingState generator))
        {
            return new RoutePoint(match.IsCatcher(wheel) ? MatchOrderKind.EmptyCatcher : MatchOrderKind.StartGenerator, generator.Position);
        }

        if (match.RaceOf(unit.Id) is Events.RaceEntry race && match.RacePlaceOf(race.Place) is Events.RacePlace place)
        {
            return new RoutePoint(MatchOrderKind.JoinRace, place.Ground.Center);
        }

        if (match.DeliveryOf(unit.Id) is Events.DeliveryErrand delivery)
        {
            return delivery.Load == 0 && match.TryGetBuilding(delivery.Source, out BuildingState source) ? new RoutePoint(MatchOrderKind.DeliverToEvent, source.Position)
                : match.GroundOfDeliveryBy(unit) is MapGeneration.ReservedPlace ground ? new RoutePoint(MatchOrderKind.DeliverToEvent, ground.Position) : null;
        }

        if (match.EnvoyErrandOf(unit.Id) is Peoples.EnvoyErrand envoy)
        {
            return new RoutePoint(MatchOrderKind.SendEnvoy, !envoy.HasGift && match.TryGetBuilding(envoy.Source, out BuildingState gift) ? gift.Position : match.PlaceOfPeople(envoy.People));
        }

        if (match.FetchOf(unit.Id) is Events.FetchErrand fetch)
        {
            return new RoutePoint(MatchOrderKind.FetchFromEvent, fetch.Load != null && match.TryGetBuilding(fetch.Home, out BuildingState home) ? home.Position : fetch.At.Center);
        }

        if (match.PostOf(unit.Id) is Events.EventPost post)
        {
            return new RoutePoint(MatchOrderKind.AttendEvent, post.Place);
        }

        if (match.GladeErrandOf(unit.Id) is Glades.GladeErrand errand && match.FindGlade(errand.Glade) is Glades.GladeState edge)
        {
            return new RoutePoint(errand.Kind switch
            {
                Glades.GladeErrandKind.Open => MatchOrderKind.OpenGlade,
                Glades.GladeErrandKind.Shut => MatchOrderKind.ShutGladeGate,
                Glades.GladeErrandKind.Force => MatchOrderKind.ForceGlade,
                Glades.GladeErrandKind.Called => MatchOrderKind.Move,
                _ => MatchOrderKind.ListenAtGlade,
            }, edge.Position);
        }

        if (match.Burdens.Count > 0 && match.BurdenOf(unit.Id) is Glades.GladeBurden burden)
        {
            return burden.IsHeld && match.TryGetBuilding(burden.To, out BuildingState home) ? new RoutePoint(MatchOrderKind.CarryBurden, home.Position) : new RoutePoint(MatchOrderKind.CarryBurden, burden.Position);
        }

        if (match.SurveyOf(unit.Id) is Glades.SurveyParty party && match.FindGlade(party.Glade) is Glades.GladeState called)
        {
            return new RoutePoint(MatchOrderKind.SendSurvey, called.Position);
        }

        if (unit.Weapon is WeaponState combat)
        {
            switch (combat.Order)
            {
                case CombatOrder.AttackMoving:
                    return new RoutePoint(MatchOrderKind.AttackMove, combat.AttackMovePoint);
                case CombatOrder.Attacking:
                    target = combat.Target.IsLive ? combat.Target.Id : EntityId.None;
                    kind = MatchOrderKind.Attack;
                    break;
                case CombatOrder.Charging when combat.Charge is { Target.IsNone: false } charge:
                    target = charge.Target;
                    kind = MatchOrderKind.Attack;
                    break;
                case CombatOrder.Rearming:
                case CombatOrder.WaitingForAmmo:
                    target = combat.RearmStation;
                    kind = MatchOrderKind.Rearm;
                    break;
            }
        }

        if (unit.Gathering is { Phase: not GatheringPhase.Idle } gathering)
        {
            if (PilePointOf(gathering) is RoutePoint atPile)
            {
                return atPile;
            }

            if (gathering.Phase is GatheringPhase.FetchingGoods or GatheringPhase.BringingGoods)
            {
                return TryLocate(match, match.EndOfHaul(unit.Id), viewer, out Vector3 end) ? new RoutePoint(MatchOrderKind.Carry, end) : null;
            }

            target = match.DropOffOf(unit.Id, gathering);
            kind = gathering.Pile.IsNone ? MatchOrderKind.AssignWorker : MatchOrderKind.GatherPile;
        }
        else if (unit.Builder is { Phase: not BuilderPhase.Idle } builder)
        {
            target = builder.ConstructionSite;
            kind = MatchOrderKind.Build;
        }
        else if (unit.Stealing is { IsUnderWay: true } theft)
        {
            target = theft.Phase == StealingPhase.CarryingHome ? theft.Home : theft.Building;
            kind = theft.Building.IsNone ? MatchOrderKind.DeliverCargo : SeesPile(match, theft.Building, viewer, out _) ? MatchOrderKind.GatherPile : MatchOrderKind.Steal;
            if (TryLocateRobbed(match, target, viewer, out Vector3 robbed, out _))
            {
                return new RoutePoint(kind, robbed);
            }
        }
        else if (unit.Retraining is RetrainState retraining)
        {
            target = retraining.Building;
            kind = MatchOrderKind.Retrain;
        }
        else if (!unit.Crewing.IsNone)
        {
            target = unit.Crewing;
            kind = MatchOrderKind.Crew;
        }
        else if (unit.Refuge is { Building.IsNone: false } refuge)
        {
            target = refuge.Building;
            kind = MatchOrderKind.TakeShelter;
        }
        else if (unit.Hurt is { Bed.IsNone: false } hurt)
        {
            target = hurt.Bed;
            kind = MatchOrderKind.TakeShelter;
        }

        if (TryLocate(match, target, viewer, out Vector3 point))
        {
            return new RoutePoint(kind, point);
        }

        return destination is Vector3 walking ? new RoutePoint(kind, walking) : null;
    }

    /// <summary>Where live Unit or building <paramref name="id"/> stands, when the viewer may know it.</summary>
    private static bool TryLocate(Match match, EntityId id, SideId? viewer, out Vector3 position)
    {
        position = default;
        if (id.IsNone)
        {
            return false;
        }

        if (match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)
        {
            position = unit.Position;
            return viewer == null || match.Fog.IsVisibleTo(viewer.Value, id);
        }

        if (match.TryGetBuilding(id, out BuildingState building) && building.IsAlive)
        {
            position = building.Position;
            return viewer == null || match.Fog.HasDiscovered(viewer.Value, id);
        }

        if (match.TryGetPile(id, out GroundPile? pile))
        {
            position = pile.Position;
            return viewer == null || match.Fog.IsVisible(viewer.Value, position);
        }

        if (match.Fleet?.Find(id) is Carts.CartState cart)
        {
            position = cart.Position;
            return viewer == null || match.Fog.IsVisibleTo(viewer.Value, id);
        }

        if (match.FlyingBalloon(id) is Links.GoodsLink balloon)
        {
            position = match.PlaceOf(balloon);
            return viewer == null || match.Fog.IsVisibleTo(viewer.Value, id);
        }

        return false;
    }
}
