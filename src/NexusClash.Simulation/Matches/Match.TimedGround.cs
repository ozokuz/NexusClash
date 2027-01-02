using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Ground that opens and closes by a clock (<see cref="TimedGroundRecord"/>, ADR 0053). When ground closes, whoever is out there is washed to the nearest open ground, and what stands there stops until it
/// opens again. How people at work get out in time is in Match.Ashore.cs, and what closes when in <see cref="GroundClock"/>.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far round a place the ground is closed for somebody to stand on closed ground, in metres: the navmesh doesn't follow the edge of a cell more exactly.</summary>
    private const float ShoreSlack = 0.6f;

    /// <summary>How far from the shore a free place for somebody who is washed there is looked for, in metres.</summary>
    private const float ShoreReach = 6f;

    /// <summary>The ways out for each mask of closed marks that came up. They follow from the Map, so they aren't walked.</summary>
    private readonly Dictionary<int, ShoreField> _shores = [];

    private GroundClock? _groundClock;

    /// <summary>What <see cref="HasTimedGround"/> found out; it follows from the settings of the match.</summary>
    private bool? _hasTimedGround;

    /// <summary>The marks that are closed now.</summary>
    private int _closedGround;

    /// <summary>The open marks everybody was warned of already.</summary>
    private int _warnedGround;

    /// <summary>How far whoever staged the match put the clock of the ground forward, in ticks.</summary>
    private int _groundShift;

    /// <summary>True in a match whose ground opens and closes.</summary>
    internal bool HasTimedGround => _hasTimedGround ??= Environment.TimedGround is TimedGroundRecord rules && Map is { Terrain.HasTimedGround: true }
        && (rules.EverClosed != 0 || (Mode.Weather != null && (Environment.Storm?.Hazards ?? []).Any(hazard => hazard.Flood is { Closed: not 0 })));

    /// <summary>The marks that are closed now, as a mask (<see cref="MapTerrain.IsClosed"/>); 0 where nothing ever closes.</summary>
    public int ClosedGround => _closedGround;

    /// <summary>True when the ground at <paramref name="place"/> is closed now.</summary>
    internal bool IsGroundClosed(Vector3 place) => _closedGround != 0 && Map!.Terrain.IsClosedAt(place, _closedGround);

    /// <summary>In how many seconds the ground at <paramref name="place"/> is open; 0 while it is.</summary>
    internal float SecondsUntilGroundOpens(Vector3 place) => IsGroundClosed(place) && GroundAhead.OpensIn(Map!.Terrain.MarkAt(place)) is not GroundForecast.Never and int ticks ? TickRate.SecondsOf(ticks) : 0f;

    /// <summary>What the ground does from now on.</summary>
    internal GroundForecast GroundAhead
    {
        get
        {
            _groundClock ??= new GroundClock(Environment.TimedGround!);
            return _groundClock.LookAhead(_tick + _groundShift, WeatherAhead());
        }
    }

    /// <summary>
    /// Puts the clock of the ground <paramref name="secondsLeft"/> before the end of turn number <paramref name="turn"/> of <see cref="TimedGroundRecord.Turns"/>, from 0: how a test, a Scenario or a screenshot
    /// stages it. What closes by that closes at once.
    /// </summary>
    public void StageTimedGround(int turn, float secondsLeft)
    {
        TimedGroundRecord rules = Environment.TimedGround ?? throw new System.InvalidOperationException("No timed ground in this match.");
        int at = 0;
        for (int i = 0; i <= turn; i++)
        {
            at += rules.Turns[i].Seconds * TickRate.TicksPerSecond;
        }

        _groundShift = at - (int)(secondsLeft * TickRate.TicksPerSecond) - (int)_tick;
        _warnedGround = 0;
        TickTimedGround();
    }

    /// <summary>Sets the ground as it is when the match begins.</summary>
    private void OpenTimedGround()
    {
        if (HasTimedGround)
        {
            _closedGround = GroundAhead.Closed;
            Pathfinder.CloseTimedGround(_closedGround);
        }
    }

    /// <summary>What the Weather does to the ground from now on, phase by phase; nothing where no Storm has a say in it.</summary>
    private IEnumerable<GroundSpell> WeatherAhead()
    {
        if (Weather is not WeatherState weather)
        {
            yield break;
        }

        WeatherRecord cycle = Mode.Weather!;
        int number = weather.Number;
        WeatherPhase phase = weather.Phase;
        int left = weather.TicksLeft;
        while (cycle.Storms <= 0 || number <= cycle.Storms)
        {
            if (phase == WeatherPhase.Calm && number > 1 && FloodOf(Environment.Storm!.OfNumber(number - 1)) is { LingerSeconds: > 0 } last)
            {
                int linger = SimMath.Clamp((last.LingerSeconds * TickRate.TicksPerSecond) - SimMath.Max(0, TicksOf(WeatherPhase.Calm) - left), 0, left - 1);
                if (linger > 0)
                {
                    yield return new GroundSpell(linger, FloodedIn(number - 1, last));
                    left -= linger;
                }
            }

            FloodRecord? flood = phase == WeatherPhase.Calm ? null : FloodOf(Environment.Storm!.OfNumber(number));
            yield return new GroundSpell(left, flood == null ? null : phase == WeatherPhase.Omen ? flood.OmenClosed : FloodedIn(number, flood), IslandsGoneBy(number, phase));
            number += phase == WeatherPhase.Storm ? 1 : 0;
            phase = phase switch { WeatherPhase.Calm => WeatherPhase.Omen, WeatherPhase.Omen => WeatherPhase.Storm, _ => WeatherPhase.Calm };
            left = TicksOf(phase);
        }
    }

    private static FloodRecord? FloodOf(StormRecord storm)
    {
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.Flood != null)
            {
                return hazard.Flood;
            }
        }

        return null;
    }

    private ShoreField ShoreWhile(int closed)
    {
        if (!_shores.TryGetValue(closed, out ShoreField? shore))
        {
            _shores[closed] = shore = new ShoreField(Map!.Terrain, closed);
        }

        return shore;
    }

    /// <summary>One tick of the ground, after the Weather: who is warned, what closes and opens, and who is on it then.</summary>
    private void TickTimedGround()
    {
        if (!HasTimedGround)
        {
            return;
        }

        TickIslands();
        TickGroundGates();
        GroundForecast ahead = GroundAhead;
        WarnOfGround(ahead);
        int closes = ahead.Closed & ~_closedGround;
        int opens = _closedGround & ~ahead.Closed;
        if (ahead.Closed != _closedGround)
        {
            _closedGround = ahead.Closed;
            _warnedGround &= ~_closedGround;
            Pathfinder.CloseTimedGround(_closedGround);
        }

        WarnThoseInTheWay(ahead, closes);
        if (GroundBurn != null)
        {
            closes = RunFlows();
        }

        BurnWhatStandsOn(closes);
        if ((closes & Environment.TimedGround!.CanFall) is not 0 and int falls)
        {
            DropIslands(falls);
        }

        StopBuildingsOnClosedGround();
        if (_closedGround != 0)
        {
            WashAshore(closes);
        }

        RenewGround(opens);
    }

    /// <summary>Tells everybody about ground that closes soon, once for each time it closes.</summary>
    private void WarnOfGround(GroundForecast ahead)
    {
        int soon = 0;
        int first = int.MaxValue;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            int bit = 1 << (mark - 1);
            if ((ahead.Closed & bit) == 0 && (_warnedGround & bit) == 0 && ahead.ClosesIn(mark) <= Environment.TimedGround!.WarnSeconds * TickRate.TicksPerSecond)
            {
                soon |= bit;
                first = SimMath.Min(first, ahead.ClosesIn(mark));
            }
        }

        if (soon != 0)
        {
            _warnedGround |= soon;
            _tickEvents.Add(new GroundCloses(_tick, SideId.Neutral, Vector3.Zero, soon, TickRate.SecondsOf(first)));
        }
    }

    /// <summary>Notes for each building whether its ground is closed and nothing holds it above that. An HQ never stands on such ground.</summary>
    private void StopBuildingsOnClosedGround()
    {
        foreach (BuildingState building in _buildings)
        {
            building.IsOnClosedGround = (_closedGround != 0 && IsOnClosedGround(building)) || IsBuried(building);
        }
    }

    private bool IsOnClosedGround(BuildingState building)
    {
        int closed = _closedGround & ~(building.Works.IsOnStilts && Environment.TimedGround!.Stilts is StiltsRecord stilts && !IsGroundFlooded ? stilts.Withstands : 0);
        return Map!.Terrain.IsAreaClosed(building.Position, building.Footprint.X * 0.5f, building.Footprint.Y * 0.5f, closed);
    }

    /// <summary>True while a Storm closes ground: stilts don't help against that.</summary>
    private bool IsGroundFlooded => IsStormOn && FloodOf(StormNow) != null;

    /// <summary>
    /// Brings everybody from closed ground to the nearest that is open. Who is out there in the tick in which it closes, with a mark in <paramref name="closes"/>, loses the load and a share of its HP, or dies where it burns; who comes
    /// there later, such as out of a building on stilts, only gets wet. Who pulls a Cart stays with it, and what lives in the water stays there.
    /// </summary>
    private void WashAshore(int closes)
    {
        Dictionary<SideId, (Vector3 Place, int Count)>? caught = null;
        foreach (UnitState unit in (UnitState[])[.. _units])
        {
            if (!unit.IsAlive || unit.IsAloft || !StandsOnClosedGround(unit.Position) || IsAheadOfFlow(unit.Position)
                || (!Map!.Terrain.IsClosedAt(unit.Position, Environment.TimedGround!.CanFall) && (unit.Hero is { IsWall: true } || IsHarnessed(unit) || LivesOnTimedGround(unit))))
            {
                continue;
            }

            Vector3 from = unit.Position;
            bool isCaught = Map!.Terrain.IsClosedAt(from, closes) && unit.Side != SideId.Neutral && !IsAwayForItself(unit) && !IsOnWayToBed(unit);
            if (isCaught && GroundBurn != null)
            {
                _ = DamageUnit(unit.Id, unit.Hp);
                continue;
            }

            InterruptedWork? work = unit.Ashore?.Work ?? (unit.CanWork && MindsGround(unit) ? RememberWork(unit) : null);
            unit.Position = ShorePlaceFor(unit, _closedGround) ?? ShoreWhile(_closedGround).NearestTo(from);
            if (work != null)
            {
                GoAshore(unit, work);
            }
            else if (!IsAwayForItself(unit) && !IsOnWayToBed(unit))
            {
                ClearOrders(unit);
                unit.Queue.Clear();
            }

            unit.Mover.Stop(this);
            if (isCaught)
            {
                LoseLoad(unit);
                DealDamage(unit.Id, SimMath.Min(unit.Hp - 1, unit.Hp * Environment.TimedGround!.HarmPercent / 100), EntityId.None);
                caught ??= [];
                caught[unit.Side] = caught.TryGetValue(unit.Side, out (Vector3 Place, int Count) so) ? so with { Count = so.Count + 1 } : (from, 1);
            }
        }

        foreach (SideId side in _sides)
        {
            if (caught != null && caught.TryGetValue(side, out (Vector3 Place, int Count) lost))
            {
                _tickEvents.Add(new UnitsWashedAshore(_tick, side, lost.Place, lost.Count));
            }
        }
    }

    /// <summary>True when everything close around <paramref name="place"/> is closed too, so nobody who walks along a shore counts.</summary>
    private bool StandsOnClosedGround(Vector3 place) =>
        IsGroundClosed(place) && IsGroundClosed(place + new Vector3(ShoreSlack, 0f, 0f)) && IsGroundClosed(place - new Vector3(ShoreSlack, 0f, 0f))
        && IsGroundClosed(place + new Vector3(0f, 0f, ShoreSlack)) && IsGroundClosed(place - new Vector3(0f, 0f, ShoreSlack));

    /// <summary>True for a neutral Unit that stays where it is when its ground closes: an animal that is at home there, or somebody whose post is out there, as in a Glade.</summary>
    private bool LivesOnTimedGround(UnitState unit) => unit.Neutral is NeutralState neutral && (Environment.FindAnimal(unit.Definition) is WildlifeRecord animal ? animal.LivesOnTimedGround : IsGroundClosed(neutral.Post));

    /// <summary>
    /// A place on the nearest ground that is open while the marks in <paramref name="closed"/> are closed, beside whoever stands there already where there is room; null when a building or something else takes up
    /// all of it.
    /// </summary>
    private Vector3? ShorePlaceFor(UnitState unit, int closed)
    {
        Vector3 shore = ShoreWhile(closed).NearestTo(unit.Position);
        Vector3? found = null;
        float radius = RadiusOf(unit);
        foreach (float ring in (System.ReadOnlySpan<float>)[0f, 1.2f, 2.4f, 3.6f])
        {
            for (int i = 0; i < (ring == 0f ? 1 : 8); i++)
            {
                if (!TrySampleNavMesh(shore + (Heading(i, 8) * ring), ShoreReach, out Vector3 sampled, ClosedTo(unit)) || Map!.Terrain.IsClosedAt(sampled, closed))
                {
                    continue;
                }

                found ??= sampled;
                if (!_units.Exists(other => other != unit && other.IsAlive && UnitMover.FlatDistance(other.Position, sampled) < radius + RadiusOf(other)))
                {
                    return sampled;
                }
            }
        }

        return found;
    }

    /// <summary>The water takes what <paramref name="unit"/> carries.</summary>
    private void LoseLoad(UnitState unit)
    {
        List<GoodAmount> load = [.. MealsOf(unit)];
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId good } hands)
        {
            load.Add(new GoodAmount(good, hands.CargoAmount));
            hands.CargoAmount = 0;
        }

        if (unit.Stolen is StolenGoods stolen)
        {
            load.Add(new GoodAmount(stolen.Good, stolen.Amount));
            unit.Stolen = null;
        }

        _stores?.Note(GoodsFlow.WashedAway, [.. load.FindAll(amount => amount.Amount > 0)]);
        if (unit.Pack is PackState pack)
        {
            (pack.Meals, pack.OtherMeals) = (0, 0);
        }
    }

    private void WalkTimedGround(IStateWalker walker)
    {
        if (!HasTimedGround)
        {
            return;
        }

        walker.Walk(ref _closedGround);
        walker.Walk(ref _warnedGround);
        walker.Walk(ref _groundShift);
        WalkFlows(walker);
        WalkIslands(walker);
        WalkGates(walker);
        foreach (BuildingState building in _buildings)
        {
            building.Works.WalkStilts(walker);
        }

        foreach (UnitState unit in EveryUnit())
        {
            bool isAshore = unit.Ashore != null;
            walker.Walk(ref isAshore);
            unit.Ashore = isAshore ? new AshoreState(InterruptedWork.Walk(walker, unit.Ashore?.Work)) : null;
        }

        if (walker.IsReading)
        {
            Pathfinder.CloseTimedGround(_closedGround);
            StopBuildingsOnClosedGround();
        }
    }
}
