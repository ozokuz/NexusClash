using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Envoys (<see cref="SendEnvoys"/>): a Worker carries a gift to a settlement in one walk and stays there as a guest, who wants for nothing. It speaks for its Side when the people decide on their flag, and asks for a
/// favour. A settlement has one, and a richer gift of another Side sends it home. So does an attack of its Side on the people or on the Side they fly the flag of, a law, and any other Order.
/// </summary>
public sealed partial class Match
{
    /// <summary>Those on their way, in Unit id order.</summary>
    private readonly List<EnvoyErrand> _envoyErrands = [];

    /// <summary>The way of <paramref name="unit"/> to a settlement; null when it isn't on one.</summary>
    internal EnvoyErrand? EnvoyErrandOf(EntityId unit)
    {
        int index = _envoyErrands.IndexOf(unit);
        return index < 0 ? null : _envoyErrands[index];
    }

    /// <summary>The people with whom <paramref name="unit"/> stays as an envoy; null for none.</summary>
    internal PeopleState? HostOf(EntityId unit)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Envoy?.Unit == unit)
            {
                return people;
            }
        }

        return null;
    }

    private bool IsEnvoy(EntityId unit) => _peoples.Count > 0 && (EnvoyErrandOf(unit) != null || HostOf(unit) != null);

    private OrderOutcome SubmitSendEnvoy(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = units.Count != 1 || order.Definition is not DefinitionId good || PeopleOf(order.Target) is not PeopleState people ? OrderRejection.InvalidOrder
                : MaySendEnvoy(issuer, people, new GoodAmount(good, order.Value)) is not OrderRejection.None and var refused ? refused
                : SendEnvoy(units[0], people, new GoodAmount(good, order.Value));
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        units[0].Queue.Clear();
        UnitTally tally = new(tag, order.Kind);
        tally.Add(OrderRejection.None);
        return tally.Outcome();
    }

    private OrderRejection MaySendEnvoy(SideId side, PeopleState people, GoodAmount gift) =>
        LearnedEffect<SendEnvoys>(side) is not SendEnvoys rule ? OrderRejection.NeedsTechnology
        : LearnedEffect<KeepEnvoysHome>(side) != null ? OrderRejection.NoEnvoysNow
        : people.Of(side).AngryUntil > 0 ? OrderRejection.PeopleAreAngry
        : people.Envoy?.Side == side ? OrderRejection.EnvoyIsThere
        : !rule.Goods.Contains(gift.Good) ? OrderRejection.NotWantedThere
        : people.Of(side).LastGift == gift.Good ? OrderRejection.SameGiftAgain
        : gift.Amount < SimMath.Max(rule.Gift, (people.Envoy?.Amount ?? 0) + 1) ? OrderRejection.GiftTooSmall
        : !HasForEvent(side, gift.Good, gift.Amount) ? OrderRejection.NotEnoughGoods
        : OrderRejection.None;

    private OrderRejection SendEnvoy(UnitState unit, PeopleState people, GoodAmount gift)
    {
        if (unit.Gathering == null || unit.Hero != null)
        {
            return OrderRejection.OnlyWorkersThere;
        }

        if (GiftSourceFor(unit.Side, people, gift) is not BuildingState source || !TryPlanWalkTo(unit, source, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        _envoyErrands.Add(new EnvoyErrand(unit.Id, unit.Side, people.Id, gift.Good, gift.Amount, source.Id, false));
        _envoyErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>The building of its Side nearest the settlement that has the whole gift.</summary>
    private BuildingState? GiftSourceFor(SideId side, PeopleState people, GoodAmount gift)
    {
        BuildingState? nearest = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsOperational && (nearest == null || DistanceToEdge(building, PlaceOf(people)) < DistanceToEdge(nearest, PlaceOf(people))) && AvailableAt(side, building, gift.Good) >= gift.Amount)
            {
                nearest = building;
            }
        }

        return nearest;
    }

    /// <summary>One tick of an envoy: on its way, or as a guest who stays where the settlement is, also when that moves.</summary>
    private void TickEnvoy(UnitState unit)
    {
        if (_peoples.Count == 0)
        {
            return;
        }

        if (HostOf(unit.Id) is PeopleState host)
        {
            if (StepTo(unit, _eventGrounds[host.Ground].Footprint, FinishEnvoy) && _tick % TickRate.TicksPerSecond == 0)
            {
                Entertain(unit);
            }

            return;
        }

        if (EnvoyErrandOf(unit.Id) is not EnvoyErrand errand)
        {
            return;
        }

        PeopleState people = PeopleOf(errand.People)!;
        if (people.Of(errand.Side).AngryUntil > 0)
        {
            FinishEnvoy(unit);
            return;
        }

        if (errand.HasGift)
        {
            if (StepTo(unit, _eventGrounds[people.Ground].Footprint, FinishEnvoy))
            {
                Arrive(unit, people, errand);
            }

            return;
        }

        if (!_buildingsById.TryGetValue(errand.Source, out BuildingState? source) || !source.IsOperational || source.Side != unit.Side || AvailableAt(unit.Side, source, errand.Good) < errand.Amount)
        {
            source = GiftSourceFor(unit.Side, people, new GoodAmount(errand.Good, errand.Amount));
            if (source == null)
            {
                FinishEnvoy(unit);
                return;
            }

            errand = errand with { Source = source.Id };
            _envoyErrands[_envoyErrands.IndexOf(unit.Id)] = errand;
        }

        if (StepTo(unit, source.NavFootprint, FinishEnvoy))
        {
            if (TryLoadForEvent(unit.Side, source, errand.Good, errand.Amount))
            {
                _envoyErrands[_envoyErrands.IndexOf(unit.Id)] = errand with { HasGift = true };
            }
            else
            {
                FinishEnvoy(unit);
            }
        }
    }

    /// <summary>A guest eats, charges and breathes what its hosts have.</summary>
    private void Entertain(UnitState unit)
    {
        unit.TicksToMeal = Mode.People is PeopleRecord people ? TicksIn(people.MealSeconds) : unit.TicksToMeal;
        if (unit.Battery is BatteryState battery)
        {
            battery.Charge = battery.Full;
        }

        if (unit.Air is AirState air)
        {
            air.Left = int.MaxValue;
            air.Breathe(unit.Position);
        }
    }

    private void Arrive(UnitState unit, PeopleState people, EnvoyErrand errand)
    {
        if ((people.Envoy is Envoy other && other.Amount >= errand.Amount) || LearnedEffect<SendEnvoys>(unit.Side) is not SendEnvoys rule)
        {
            // Somebody was there first with as much. The gift goes home, too.
            _tickEvents.Add(new PeopleTurned(_tick, unit.Side, PlaceOf(people), people.Event, PeopleNews.EnvoyRefused));
            FinishEnvoy(unit);
            return;
        }

        SendEnvoyHome(people, PeopleNews.EnvoyOutdone);
        _envoyErrands.RemoveAt(_envoyErrands.IndexOf(unit.Id));
        NoteUsedFromHand(new GoodAmount(errand.Good, errand.Amount));
        unit.Mover.Stop(this);
        people.Of(unit.Side).LastGift = errand.Good;
        people.Envoy = new Envoy(unit.Id, unit.Side, errand.Good, errand.Amount, rule.Favours, rule.Voice);
        _tickEvents.Add(new PeopleTurned(_tick, unit.Side, PlaceOf(people), people.Event, PeopleNews.EnvoyCame));
    }

    private OrderRejection AskFavour(SideId side, EntityId target, int value)
    {
        (FavourKind kind, SideId? against) = FavourAsk.Read(value);
        if (PeopleOf(target) is not PeopleState people || !System.Enum.IsDefined(kind) || (kind == FavourKind.Gate) != against.HasValue || (against is SideId named && !AreRivals(side, named)))
        {
            return OrderRejection.InvalidOrder;
        }

        if (people.Envoy is not Envoy envoy || envoy.Side != side)
        {
            return OrderRejection.NoEnvoyThere;
        }

        if (LearnedEffect<SendEnvoys>(side) is not SendEnvoys rule)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (envoy.FavoursLeft == 0)
        {
            return OrderRejection.NoFavourLeft;
        }

        people.Envoy = envoy with { FavoursLeft = envoy.FavoursLeft - 1 };
        people.Favours.Add(kind switch
        {
            FavourKind.Shelter => new Favour(kind, side, SideId.Neutral, WeatherCycle, rule.ShelterRange),
            FavourKind.Guide => new Favour(kind, side, SideId.Neutral, WeatherCycle + rule.GuideCycles - 1, rule.GuideRange),
            _ => new Favour(kind, side, against!.Value, WeatherCycle + rule.GateCycles - 1, 0f),
        });
        if (against is SideId shut)
        {
            _tickEvents.Add(new PeopleTurned(_tick, shut, PlaceOf(people), people.Event, PeopleNews.GateShut));
        }

        return OrderRejection.None;
    }

    /// <summary>True at a settlement that takes in the people of <paramref name="side"/> while this Storm is on.</summary>
    private bool IsAtShelterOf(SideId side, Vector3 place)
    {
        foreach (PeopleState people in _peoples)
        {
            foreach (Favour favour in people.Favours)
            {
                if (favour.Kind == FavourKind.Shelter && favour.For == side && UnitMover.FlatDistance(place, PlaceOf(people)) <= (_eventGrounds[people.Ground].Size.X * 0.5f) + favour.Range)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when somebody on <paramref name="viewer"/>'s Team has a guide, and <paramref name="place"/> is near a settlement.</summary>
    private bool IsSeenByGuide(SideId viewer, Vector3 place)
    {
        float range = GuideRangeOf(viewer);
        return range > 0f && _peoples.Exists(people => UnitMover.FlatDistance(place, PlaceOf(people)) <= range);
    }

    /// <summary>How far round each people its guides see for <paramref name="viewer"/>'s Team; 0 without one.</summary>
    private float GuideRangeOf(SideId viewer)
    {
        float range = 0f;
        foreach (PeopleState people in _peoples)
        {
            foreach (Favour favour in people.Favours)
            {
                range = favour.Kind == FavourKind.Guide && AreAllies(favour.For, viewer) ? SimMath.Max(range, favour.Range) : range;
            }
        }

        return range;
    }

    /// <summary><paramref name="attacker"/> hit <paramref name="victim"/>: the friends of that one have no envoy of the attacker any more.</summary>
    private void OffendHosts(SideId attacker, SideId victim)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Envoy?.Side == attacker && people.Flag == victim)
            {
                SendEnvoyHome(people, PeopleNews.EnvoyThrownOut);
            }
        }
    }

    private void SendEnvoyHome(PeopleState people, PeopleNews news)
    {
        if (people.Envoy is not Envoy envoy)
        {
            return;
        }

        _tickEvents.Add(new PeopleTurned(_tick, envoy.Side, PlaceOf(people), people.Event, news));
        if (_unitsById.TryGetValue(envoy.Unit, out UnitState? unit))
        {
            FinishEnvoy(unit);
        }

        people.Envoy = null;
    }

    /// <summary>A law may forbid envoys: then all of them go home.</summary>
    private void SendEnvoysHomeForLaw()
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Envoy is Envoy envoy && LearnedEffect<KeepEnvoysHome>(envoy.Side) != null)
            {
                SendEnvoyHome(people, PeopleNews.EnvoyRecalled);
            }
        }

        foreach (EnvoyErrand errand in _envoyErrands.ToArray())
        {
            if (LearnedEffect<KeepEnvoysHome>(errand.Side) != null && _unitsById.TryGetValue(errand.Unit, out UnitState? unit))
            {
                FinishEnvoy(unit);
            }
        }
    }

    private void FinishEnvoy(UnitState unit)
    {
        DropEnvoy(unit.Id);
        unit.Mover.Stop(this);
        if (unit.Queue.Count == 0)
        {
            SendHome(unit);
        }
    }

    /// <summary><paramref name="unit"/> does something else from now on. A gift it still has is laid down.</summary>
    private void DropEnvoy(EntityId unit)
    {
        if (_peoples.Count == 0)
        {
            return;
        }

        if (HostOf(unit) is PeopleState host)
        {
            host.Envoy = null;
        }

        if (EnvoyErrandOf(unit) is EnvoyErrand errand)
        {
            _envoyErrands.Remove(errand);
            if (errand.HasGift)
            {
                GiveBack(errand.Side, new GoodAmount(errand.Good, errand.Amount), _unitsById.TryGetValue(unit, out UnitState? carrier) ? carrier.Position : default);
            }
        }
    }
}
