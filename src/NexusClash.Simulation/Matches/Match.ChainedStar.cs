using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>The Chained Star and the spark of it that is a Relic: what it burns once nothing holds it, whom it warms, and whose it is where it goes from Side to Side.</summary>
public sealed partial class Match
{
    /// <summary>How fast a star drifts, in metres a second.</summary>
    private const float DriftSpeed = 0.8f;

    private readonly List<LooseStar> _looseStars = [];
    private readonly List<PassedStar> _passedStars = [];

    void IEventHost.LoosenStar(ContestResult result, int damage, int cells, int seconds)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        glade.HasCentre = false;
        PushCover(_glades.IndexOf(glade));
        if (TallestNear(glade.Position) is BuildingState target)
        {
            _looseStars.Add(new LooseStar(glade.Position, target.Id, damage, cells * BuildGrid.CellSize, seconds));
            TellEverybody(ForbiddenNewsKind.StarLoose, target.Side, glade, thing: target.Definition);
        }
    }

    void IEventHost.EndStorm(ContestResult result)
    {
        if (_weather is { Phase: WeatherPhase.Storm } storm)
        {
            storm.TicksLeft = 1;
            storm.Strikes = StrikesDue(storm);
            FollowWeather();
            TellEverybody(ForbiddenNewsKind.StormEnded, result.Winners.FirstOrDefault(SideId.Neutral), result.Glade);
        }
    }

    void IEventHost.PassStarOn(ContestResult result, PassStarOn star)
    {
        if (result.Glade is GladeState glade && result.Winners.Any())
        {
            Hold(new PassedStar(glade.Id, result.Winners.First(), star.Hands, 0, star.Price, star.Card.Id), star);
        }
    }

    private void Hold(PassedStar held, PassStarOn star)
    {
        _passedStars.Add(held with { NextAt = _tick + TicksOf(star.Seconds) });
        PutInPlay(star.Card, new CardTarget(Side: held.Holder));
    }

    private void TickStars()
    {
        for (int i = _passedStars.Count - 1; i >= 0; i--)
        {
            if (_passedStars[i].NextAt <= _tick)
            {
                PassedStar held = _passedStars[i];
                _passedStars.RemoveAt(i);
                PassOn(held);
            }
        }

        for (int i = _looseStars.Count - 1; i >= 0; i--)
        {
            if (Drift(_looseStars[i]) is LooseStar next)
            {
                _looseStars[i] = next;
            }
            else
            {
                _looseStars.RemoveAt(i);
            }
        }
    }

    /// <summary>The star goes to the rival with most Credits, who pays for it whether it wants it or not. Whoever has it last pays for the damage.</summary>
    private void PassOn(PassedStar held)
    {
        GladeState glade = _glades.First(glade => glade.Id == held.Glade);
        PassStarOn star = ContentOf(glade).AllEffects.OfType<PassStarOn>().First();
        IEventHost host = this;
        if (held.Hands <= 1)
        {
            if (!IsOutOfPlay(held.Holder))
            {
                host.Charge(held.Holder, new Credits(star.Fine));
                TellEverybody(ForbiddenNewsKind.StarPaid, held.Holder, glade, amount: star.Fine);
            }

            return;
        }

        SideId? next = _sides.Where(side => side != held.Holder && !IsOutOfPlay(side) && !AreAllies(side, held.Holder)).OrderByDescending(side => BooksOf(side)!.Credits).ThenBy(side => side).Select(side => (SideId?)side).FirstOrDefault();
        if (next is not SideId buyer)
        {
            return;
        }

        Credits price = new(held.Price);
        host.Charge(buyer, price);
        host.Pay(held.Holder, price);
        TellEverybody(ForbiddenNewsKind.StarPassed, buyer, glade, held.Holder, amount: held.Price);
        Hold(held with { Holder = buyer, Hands = held.Hands - 1, Price = (int)((long)held.Price * star.FallsPerMille / 1000) }, star);
    }

    /// <summary>One tick of <paramref name="star"/>; null once it has burned out. Without anything to drift to it goes out.</summary>
    private LooseStar? Drift(LooseStar star)
    {
        bool isThere = star.Target.IsNone;
        if (!isThere)
        {
            if (!_buildingsById.TryGetValue(star.Target, out BuildingState? target) || !target.IsAlive)
            {
                if (TallestNear(star.Position) is not { } next)
                {
                    return null;
                }

                target = next;
            }

            Vector3 way = target.Position - star.Position;
            way.Y = 0f;
            float left = way.Length();
            float step = DriftSpeed / TickRate.TicksPerSecond;
            isThere = left <= step;
            Vector3 position = isThere ? target.Position : star.Position + (way * (step / left));
            star = star with { Target = target.Id, Position = position };
        }

        if (_tick % TickRate.TicksPerSecond != 0)
        {
            return star;
        }

        Burn(star);
        star = isThere ? star with { SecondsLeft = star.SecondsLeft - 1 } : star;
        return star.SecondsLeft > 0 ? star : null;
    }

    private void Burn(LooseStar star)
    {
        foreach (BuildingState building in _buildings.Where(building => building.IsAlive && building.Side != SideId.Neutral && DistanceToEdge(building, star.Position) <= star.Radius).ToArray())
        {
            DealDamage(building.Id, star.Damage, EntityId.None);
        }

        foreach (UnitState unit in _units.Where(unit => unit.CanBeHit && UnitEdgeDistance(unit, star.Position) <= star.Radius).ToArray())
        {
            DealDamage(unit.Id, star.Damage, EntityId.None);
        }
    }

    /// <summary>A lantern whose carrier died breaks, and burns where it fell. The spark lies in the middle of that.</summary>
    private void BreakLantern(GladeBurden burden, Vector3 place)
    {
        if (RelicOf(burden)?.PowerOf<BurnWhenDropped>() is BurnWhenDropped burn)
        {
            _looseStars.Add(new LooseStar(place, EntityId.None, burn.Damage, burn.Cells * BuildGrid.CellSize, burn.Seconds));
        }
    }

    private Vector3 PlaceNowOf(GladeBurden burden) => burden.IsHeld && _unitsById.TryGetValue(burden.Carrier, out UnitState? carrier) ? carrier.Position : burden.Position;

    /// <summary>True for whoever stands so near a spark of the star that no Storm does anything to them.</summary>
    private bool IsWarmedByStar(UnitState unit)
    {
        foreach (GladeBurden burden in _burdens)
        {
            if (RelicOf(burden)?.PowerOf<WarmThoseNear>() is WarmThoseNear warm && Vector3.Distance(PlaceNowOf(burden), unit.Position) <= warm.Cells * BuildGrid.CellSize)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The Relic of <paramref name="side"/> that makes power now, and the building it is in; null without one.</summary>
    private RelicSource? PowerRelicOf(SideId side) =>
        _burdens.Count > 0 && WorkingRelicOf(side) is GladeBurden relic && RelicOf(relic)!.PowerOf<GivePower>() is GivePower power ? new RelicSource(relic.To, power.Power, power.Reach) : null;

    /// <summary>What of stars everybody sees now, wherever it is.</summary>
    internal IEnumerable<(Vector3 Position, StarKind Kind)> StarsInSight()
    {
        foreach (LooseStar star in _looseStars)
        {
            yield return (star.Position, star.Target.IsNone ? StarKind.Fire : StarKind.Adrift);
        }

        foreach (GladeBurden burden in _burdens)
        {
            if (RelicOf(burden)?.PowerOf<ShineForAll>() != null)
            {
                yield return (PlaceNowOf(burden), StarKind.Lantern);
            }
        }

        if (GladeRules == null)
        {
            yield break;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && Definitions.GetBuilding(building.Definition).ShinesForAll)
            {
                yield return (building.Position, StarKind.Bound);
            }
        }
    }
}
