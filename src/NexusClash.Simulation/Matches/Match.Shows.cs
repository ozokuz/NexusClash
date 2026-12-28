using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>A people that moves into a town, plays there and brings joy, as long as enough people watch.</summary>
public sealed partial class Match
{
    /// <summary>How far from its home it settles at most when somebody has built there meanwhile, in cells.</summary>
    private const int HomeSearchCells = 20;

    /// <summary>What a show brings the people of <paramref name="side"/> now; null for nothing.</summary>
    private BringJoy? JoyOf(SideId side)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Stage is { WasFull: true } stage && stage.Host == side)
            {
                return GiftFrom<BringJoy>(people);
            }
        }

        return null;
    }

    /// <summary>How fast the Units of <paramref name="side"/> work for joy, where nobody knows comforts.</summary>
    private float JoySpeedOf(SideId side) => _peoples.Count == 0 || side == SideId.Neutral || FactionOf(side).Mood is { Comforts.Count: > 0 } ? 1f : JoyOf(side)?.WorkSpeed ?? 1f;

    private PlacementRejection RoomFor(SideId side, BuildingRecord settlement, BuildPlacement placement, Vector3 center) =>
        Reject(side, settlement, placement, center, PlacementPurpose.Move) is not PlacementRejection.None and var rejection ? rejection : CheckPhysicalRoom(settlement, placement, center);

    /// <summary>True when <paramref name="settlement"/> has room on the ground near <paramref name="point"/>, as far as <paramref name="side"/> can tell.</summary>
    internal bool HasRoomFor(SideId side, DefinitionId settlement, Vector3 point)
    {
        BuildingRecord record = Definitions.GetBuilding(settlement) with { Buildable = true };
        BuildPlacement placement = BuildGrid.Near(record, point);
        return RoomFor(side, record, placement, GroundCenterOf(record, placement)) == PlacementRejection.None;
    }

    private OrderRejection Invite(PeopleState people, FillHouse wish, SideId side, Vector3 point)
    {
        Stage stage = people.Stage!;
        if (stage.Host != null)
        {
            return OrderRejection.PeopleHaveHost;
        }

        if (people.Of(side).AngryUntil > 0)
        {
            return OrderRejection.PeopleAreAngry;
        }

        if (stage.Last == side)
        {
            return OrderRejection.PeopleJustLeft;
        }

        BuildingRecord record = Definitions.GetBuilding(people.Record.Settlement) with { Buildable = true };
        BuildPlacement placement = BuildGrid.Near(record, point);
        Vector3 center = GroundCenterOf(record, placement);
        if (!_buildings.Exists(building => building.Side == side && building.IsOperational && UnitMover.FlatDistance(building.Position, center) <= wish.TownRange))
        {
            return OrderRejection.TooFarFromTown;
        }

        PlacementRejection rejection = RoomFor(side, record, placement, center);
        if (rejection == PlacementRejection.None && !TryClearPlace(side, record, placement))
        {
            rejection = PlacementRejection.BlockedByUnit;
        }

        if (rejection != PlacementRejection.None)
        {
            return OrderRejections.From(rejection);
        }

        MoveSettlement(people, placement);
        stage.MoveIn(side, WeatherCycle);
        _tickEvents.Add(new PeopleTurned(_tick, side, PlaceOf(people), people.Event, PeopleNews.MovedIn));
        return OrderRejection.None;
    }

    private void MoveSettlement(PeopleState people, BuildPlacement placement)
    {
        BuildingState settlement = _buildingsById[people.Building];
        MoveTo(settlement, placement);
        _eventGrounds[people.Ground] = _eventGrounds[people.Ground] with { Position = settlement.Position };
        for (int i = 0; i < people.Folk.Count; i++)
        {
            if (_unitsById.TryGetValue(people.Folk[i], out UnitState? unit))
            {
                unit.Neutral?.Follow(NeutralGoal.Wander(FolkReach, FolkPauseSeconds, FolkSpot(people, i)), unit.Position);
            }
        }
    }

    /// <summary>Counts the crowd once a second. A show ends when it was long enough.</summary>
    private void TickShows()
    {
        if (_tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            if (people.Stage is not { Host: SideId host } stage || people.Record.WishOf<FillHouse>() is not FillHouse wish)
            {
                continue;
            }

            stage.Crowd = 0;
            float reach = (_eventGrounds[people.Ground].Size.X * 0.5f) + wish.Range;
            foreach (UnitState unit in _units)
            {
                stage.Crowd += unit is { IsAlive: true, Gathering: not null, Hero: null } && unit.Side == host && UnitMover.FlatDistance(unit.Position, PlaceOf(people)) <= reach ? 1 : 0;
            }

            stage.IsShow = stage.Watched < wish.Seconds && stage.Crowd >= CrowdWanted(wish, host);
            stage.Watched += stage.IsShow ? 1 : 0;
        }
    }

    internal int CrowdWanted(FillHouse wish, SideId host) => SimMath.Max(1, ((CountWorkers(host) * wish.PerMille) + 999) / 1000);

    /// <summary>A cycle was judged: whoever had a full house laughs in the next one. They leave a Side they are angry at with one of its Carts, and any other after some cycles.</summary>
    private void EndShows(PeopleState people)
    {
        if (people.Stage is not Stage stage || people.Record.WishOf<FillHouse>() is not FillHouse wish)
        {
            return;
        }

        if (stage.Host is not SideId host)
        {
            stage.ForgetLast();
            return;
        }

        bool isAngry = people.Of(host).AngryUntil > 0;
        if (!isAngry && !IsOutOfPlay(host) && WeatherCycle - stage.Since < wish.StaysCycles)
        {
            stage.BeginCycle(stage.Watched >= wish.Seconds);
            return;
        }

        if (isAngry)
        {
            TakeCart(host, PlaceOf(people));
        }

        LeaveTown(people, isAngry || IsOutOfPlay(host) ? null : host);
    }

    private void LeaveTown(PeopleState people, SideId? friend)
    {
        SideId host = people.Stage!.Host!.Value;
        if (FindHome(people) is BuildPlacement home)
        {
            MoveSettlement(people, home);
        }

        people.Stage.MoveOut(friend);
        _tickEvents.Add(new PeopleTurned(_tick, host, PlaceOf(people), people.Event, PeopleNews.MovedOut));
    }

    /// <summary>The free ground nearest to where <paramref name="people"/> lived at first; null when there is none, and it stays.</summary>
    private BuildPlacement? FindHome(PeopleState people)
    {
        BuildingRecord record = Definitions.GetBuilding(people.Record.Settlement);
        for (int ring = 0; ring <= HomeSearchCells; ring++)
        {
            for (int x = -ring; x <= ring; x++)
            {
                for (int z = -ring; z <= ring; z += SimMath.Abs(x) == ring ? 1 : SimMath.Max(1, 2 * ring))
                {
                    BuildPlacement placement = BuildGrid.Near(record, people.Stage!.Home + (new Vector3(x, 0f, z) * BuildGrid.CellSize));
                    Vector3 center = GroundCenterOf(record, placement);
                    Vector2 half = BuildGrid.FootprintOf(record, placement.Rotation) * 0.5f;
                    SiteArea area = new(center, half.X, half.Y, 0f);
                    if (BuildGrid.Contains(record, placement) && CheckPhysicalRoom(record, placement, center) == PlacementRejection.None && !_units.Exists(unit => unit.IsAlive && IsOnFootprint(unit, area)))
                    {
                        return placement;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>The Cart of <paramref name="side"/> nearest to <paramref name="place"/> is theirs now. Some of what is on it falls off.</summary>
    private void TakeCart(SideId side, Vector3 place)
    {
        CartState? nearest = null;
        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            if (cart.Side == side && (nearest == null || UnitMover.FlatDistance(cart.Position, place) < UnitMover.FlatDistance(nearest.Position, place)))
            {
                nearest = cart;
            }
        }

        if (nearest != null)
        {
            LoseCart(_fleet!, nearest);
        }
    }

    /// <summary>True when <see cref="IsSeenByGuests"/> can be true anywhere for <paramref name="viewer"/>'s Team.</summary>
    internal bool SeesWithGuests(SideId viewer) => _peoples.Count > 0 && (GuideRangeOf(viewer) > 0f || _peoples.Exists(people => HostShowing(people, viewer) != null));

    /// <summary>The Side in whose town <paramref name="people"/> give a show that <paramref name="viewer"/>'s Team is a guest of; null without one.</summary>
    private SideId? HostShowing(PeopleState people, SideId viewer) =>
        people.Stage is { IsShow: true, Host: SideId host } && GiftFrom<BringJoy>(people) is BringJoy joy && HasGuest(people, viewer, joy.GuestLiking) ? host : null;

    /// <summary>True when <paramref name="viewer"/>'s Team is among the guests of a show, and <paramref name="place"/> is in sight of a building of the town.</summary>
    internal bool IsSeenByGuests(SideId viewer, Vector3 place)
    {
        if (_peoples.Count > 0 && IsSeenByGuide(viewer, place))
        {
            return true;
        }

        foreach (PeopleState people in _peoples)
        {
            if (HostShowing(people, viewer) is not SideId host)
            {
                continue;
            }

            foreach (BuildingState building in _buildings)
            {
                if (building.Side == host && building.IsAlive && UnitMover.FlatDistance(building.Position, place) <= SimMath.Max(1f, Definitions.GetBuilding(building.Definition).SightRange))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasGuest(PeopleState people, SideId viewer, int liking)
    {
        foreach (SideId side in _sides)
        {
            if (AreAllies(side, viewer) && people.Of(side).Liking >= liking)
            {
                return true;
            }
        }

        return false;
    }
}
