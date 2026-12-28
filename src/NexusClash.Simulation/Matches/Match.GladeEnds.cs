using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What the clocks and Choices of dangerous Glades do once: a blast, Deposits under the floor, people who come out, and the Weather.</summary>
public sealed partial class Match
{
    /// <summary>Who works for a Side only until a Storm, in the order they came.</summary>
    private readonly List<LentWorker> _lent = [];

    /// <summary>What people are glad of, in the order it came.</summary>
    private readonly List<GladeThanks> _gladeThanks = [];

    void IEventHost.Blast(ContestResult result, Blast blast)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        _tickEvents.Add(new GladeBlasted(_tick, result.Winners.FirstOrDefault(SideId.Neutral), glade.Position));
        glade.HasCentre = false;
        for (int cell = 0; blast.BurnsCover && cell < glade.Screen.Count; cell++)
        {
            if (glade.Screen[cell])
            {
                ((IGladeHost)this).Clear(glade, cell);
            }
        }

        PushCover(_glades.IndexOf(glade));
        float reach = blast.Cells * BuildGrid.CellSize;
        BuildingState[] buildings = [.. _buildings.Where(building => building.IsAlive && building.Side != SideId.Neutral && DistanceToEdge(building, glade.Position) <= reach)];
        foreach (BuildingState building in buildings.Where(building => building.IsAlive))
        {
            DealDamageButSpareHq(building, blast.Damage);
        }

        // Whoever a building let out is hit as well.
        foreach (UnitState unit in _units.Where(unit => unit.CanBeHit && UnitEdgeDistance(unit, glade.Position) <= reach && !IsCreature(unit)).ToArray())
        {
            DealDamage(unit.Id, blast.Damage, EntityId.None);
            Hurt(unit, HurtCause.Event);
        }
    }

    void IEventHost.OpenDeposits(ContestResult result, OpenDeposit deposits)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        if (deposits.TakesCentre)
        {
            glade.HasCentre = false;
            PushCover(_glades.IndexOf(glade));
        }

        for (int i = 0; i < deposits.Count; i++)
        {
            if (FindDepositSpot(glade) is Vector3 spot)
            {
                CreateDeposit(deposits.Good, spot, deposits.Yield);
            }
        }
    }

    /// <summary>The place nearest the middle of <paramref name="glade"/> where a Deposit overlaps no building, no other and nothing that stands there; null when the open space is full.</summary>
    private Vector3? FindDepositSpot(GladeState glade)
    {
        Vector2 half = Settings.ClusterDepositFootprint * 0.5f;
        NavFootprint? centre = CentreOf(glade);
        IEnumerable<int> cells = Enumerable.Range(0, glade.Screen.Count).Where(glade.Screen.IsInside).OrderBy(cell => SimMath.DistanceSquared(glade.Screen.CenterOf(cell), glade.Position)).ThenBy(cell => cell);
        foreach (int cell in cells)
        {
            Vector3 spot = BuildGrid.SnapFootprint(glade.Screen.CenterOf(cell), Settings.ClusterDepositFootprint);
            if (!OverlapsBuilding(spot, half.X, half.Y, _ => true) && !(centre is NavFootprint taken && Overlaps(taken, spot, half.X, half.Y))
                && !DepositsTouching(spot, half.X, half.Y).Any(deposit => Overlaps(FootprintOf(deposit), spot, half.X, half.Y)))
            {
                return spot;
            }
        }

        return null;
    }

    void IEventHost.GivePeople(ContestResult result, GivePeople people)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        Vector3 inside = PlaceInside(glade);
        foreach (SideId side in SidesOf(result, people.Whose))
        {
            for (int i = 0; i < people.Count; i++)
            {
                UnitState unit = AddUnit(side, WorkerOf(side), BesideOthers(inside, i), 0f);
                if (people.UntilStorm && _weather is WeatherState weather)
                {
                    _lent.Add(new LentWorker(unit.Id, weather.Number + (IsStormOn ? 1 : 0)));
                }

                if (people.AreHurt)
                {
                    Hurt(unit, HurtCause.Event);
                }
                else
                {
                    SendHome(unit);
                }
            }
        }
    }

    /// <summary>Those who were only lent lie down again as soon as their Storm begins.</summary>
    private void TickLent()
    {
        for (int i = _lent.Count - 1; i >= 0; i--)
        {
            LentWorker lent = _lent[i];
            UnitState? unit = EveryUnit().FirstOrDefault(each => each.Id == lent.Unit);
            if (unit is not { IsAlive: true })
            {
                _lent.RemoveAt(i);
            }
            else if (_weather is { Phase: WeatherPhase.Storm } storm && storm.Number >= lent.UntilStorm)
            {
                _lent.RemoveAt(i);
                if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? inside))
                {
                    LeaveBuilding(unit, inside);
                }

                DropCargoOf(unit);
                ReturnStolen(unit);
                TakeOffMap(unit);
            }
        }
    }

    void IEventHost.BringWeather(int perMille)
    {
        if (_weather is { Phase: not WeatherPhase.Storm } weather)
        {
            MeasureStorm();
            weather.Turn(WeatherPhase.Storm, SimMath.Max(1, (int)((long)TicksOf(WeatherPhase.Storm) * perMille / 1000)));
            weather.MudTicks = MudTicksOf(weather);
            weather.Strikes = StrikesDue(weather);
            FollowWeather();
        }
        else if (ShockRules is ShocksRecord rules && (_forecast ?? DrawForecast(rules, _shockRound++)) is Forecast next)
        {
            _forecast = next with { ToldAt = SimMath.Min(next.ToldAt, _tick), HitsAt = _tick, EndsAt = _tick + (next.EndsAt - next.HitsAt) };
            if (next.ToldAt >= _tick)
            {
                _ticker!.Add(new ShockAnnounced(_tick, next.Shock));
            }
        }
    }

    void IEventHost.LiftMood(ContestResult result, int steps, int weatherCycles)
    {
        foreach (SideId side in result.Winners)
        {
            _gladeThanks.Add(new GladeThanks(side, steps, _tick + (weatherCycles * CycleTicks)));
        }
    }

    /// <summary>How many steps the people of <paramref name="side"/> are gladder for what was done in Glades, or with <paramref name="isShame"/> how many less glad, below 0.</summary>
    private int ThanksOf(SideId side, bool isShame = false) => _gladeThanks.Where(thanks => thanks.Side == side && thanks.Until > _tick && thanks.Steps < 0 == isShame).Sum(thanks => thanks.Steps);

    void IEventHost.HurtCrew(ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            if (result.Glade is GladeState glade && CampOf(glade, side) is GladeCamp camp)
            {
                HurtCrewOf(camp, spares: 0);
            }
        }
    }

    /// <summary>Everybody at work in <paramref name="camp"/> but the first <paramref name="spares"/> comes out of it hurt.</summary>
    private void HurtCrewOf(GladeCamp camp, int spares)
    {
        BuildingState building = _buildingsById[camp.Building];
        foreach (UnitState unit in UnitsInsideOf(camp.Building).Where(unit => unit.IsAlive && unit.IsOfCrew).Skip(spares).ToArray())
        {
            ClearOrders(unit);
            unit.Queue.Clear();
            LeaveBuilding(unit, building);
            Hurt(unit, HurtCause.Event);
        }
    }

    void IEventHost.PlayCardFor(ContestResult result, PlayCardFor play)
    {
        switch (play.Card.Target)
        {
            case CardTargetKind.Good when _market?.Trades(play.Good!.Value) == false:
                break;
            case CardTargetKind.Good:
                PutInPlay(play.Card, new CardTarget(Good: play.Good));
                break;
            case CardTargetKind.World:
                PutInPlay(play.Card, default);
                break;
            case CardTargetKind.OwnBuilding or CardTargetKind.RivalBuilding:
                foreach (SideId side in SidesOf(result, play.Whose))
                {
                    if (result.Glade is GladeState glade && BuildingNear(glade, building => building.Side == side && SourceOf(building) != null) is BuildingState works)
                    {
                        PutInPlay(play.Card, new CardTarget(works.Id));
                    }
                }

                break;
            default:
                foreach (SideId side in SidesOf(result, play.Whose))
                {
                    PutInPlay(play.Card, new CardTarget(Side: side));
                }

                break;
        }
    }

    private void WalkGladeEnds(IStateWalker walker)
    {
        WalkList<LentWorker>(walker, _lent, lent => LentWorker.Walk(walker, lent));
        WalkList<GladeThanks>(walker, _gladeThanks, thanks => GladeThanks.Walk(walker, thanks));
    }
}
