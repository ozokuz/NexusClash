using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>A people that wants no war near it, and that stands between two armies once for each flag.</summary>
public sealed partial class Match
{
    /// <summary><paramref name="attacker"/> hit something of <paramref name="victim"/> at <paramref name="place"/>: a people near there remembers who began.</summary>
    private void NoteFight(SideId? attacker, SideId victim, Vector3 place)
    {
        if (_peoples.Count == 0 || attacker is not SideId side || !AreRivals(side, victim))
        {
            return;
        }

        OffendHosts(side, victim);
        foreach (PeopleState people in _peoples)
        {
            if (people.Valley is { StruckFirst: null } valley && people.Record.WishOf<KeepQuiet>() is KeepQuiet quiet && UnitMover.FlatDistance(PlaceOf(people), place) <= quiet.Range)
            {
                valley.StruckFirst = side;
                _tickEvents.Add(new PeopleTurned(_tick, side, PlaceOf(people), people.Event, PeopleNews.Disturbed));
            }
        }
    }

    private OrderRejection StandUp(PeopleState people, StandBetween gift, SideId side, Vector3 point)
    {
        Valley valley = people.Valley!;
        if (people.Flag != side)
        {
            return OrderRejection.NotYoursToSay;
        }

        if (valley.HasStood)
        {
            return OrderRejection.PeopleStoodUp;
        }

        if (NobodyComes)
        {
            return OrderRejection.PeopleGiveNothing;
        }

        if (!TrySampleNavMesh(point, WalkerSampleDistance, out Vector3 place))
        {
            return OrderRejection.TargetUnreachable;
        }

        long comesAt = _tick + TicksOf(gift.DelaySeconds);
        valley.Send(place, comesAt, comesAt + TicksOf(gift.StaySeconds));
        for (int i = 0; i < people.Folk.Count; i++)
        {
            Vector3 spot = place + (Direction(i * 2 * SimMath.Pi / people.Folk.Count) * FolkReach);
            if (_unitsById.TryGetValue(people.Folk[i], out UnitState? unit) && unit.Neutral is NeutralState neutral)
            {
                neutral.Follow(NeutralGoal.Stand(TrySampleNavMesh(spot, WalkerSampleDistance, out Vector3 seat) ? seat : place), unit.Position);
            }
        }

        _tickEvents.Add(new PeopleTurned(_tick, side, place, people.Event, PeopleNews.StoodUp));
        return OrderRejection.None;
    }

    private void TickTruces()
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Valley is not { ComesAt: > 0 } valley || people.Gift<StandBetween>() is not StandBetween gift)
            {
                continue;
            }

            if (_tick == valley.ComesAt)
            {
                _long!.Rings.Add(new PeaceRing(people.Id, valley.Place, gift.Radius, valley.LeavesAt, IsArena: false));
            }
            else if (_tick >= valley.LeavesAt)
            {
                valley.ComeHome();
                foreach (EntityId id in people.Folk)
                {
                    if (_unitsById.TryGetValue(id, out UnitState? unit))
                    {
                        unit.Neutral?.Follow(NeutralGoal.Wander(FolkReach, FolkPauseSeconds, FolkSpot(people, people.Folk.IndexOf(id))), unit.Position);
                    }
                }
            }
        }
    }
}
