using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Weather cycle of a Match mode that has one (<see cref="WeatherRecord"/>), in a world with Storms (<see cref="StormRecord"/>): one clock for
/// everybody that goes from the Calm to the Omen to the Storm and round again. What the Storm does is in Match.Hazards.cs, how people get out
/// of it in Match.Shelter.cs. Chance comes from the <see cref="StormPlan"/> alone.
/// </summary>
public sealed partial class Match
{
    private readonly WeatherState? _weather;

    /// <summary>The Storm that is on or comes next. Worked out from the Map seed, so not walked.</summary>
    private StormPlan? _stormPlan;
    private (int Number, StormRecord? Storm) _stormNow;

    /// <summary>The clock; null where no Storm ever comes, or none any more.</summary>
    internal WeatherState? Weather => IsWeatherOver ? null : _weather;

    /// <summary>True once the last Storm of a world that has only so many is over (<see cref="WeatherRecord.Storms"/>).</summary>
    private bool IsWeatherOver => _weather != null && Mode.Weather!.Storms is > 0 and int last && _weather.Number > last;

    /// <summary>True when Storms come in this match.</summary>
    private bool HasStorms => Mode.Weather != null && Environment.Storm != null;

    /// <summary>True while a Storm is on.</summary>
    public bool IsStormOn => _weather is { Phase: WeatherPhase.Storm };

    /// <summary>The plan of the Storm that is on or comes next.</summary>
    internal StormPlan ComingStorm
    {
        get
        {
            if (_stormPlan?.Number != _weather!.Number)
            {
                _stormPlan = new StormPlan(Settings.MapSeed, _weather.Number, Map?.Size ?? Settings.MapSize);
            }

            return _stormPlan;
        }
    }

    /// <summary>The Storm that is on or comes next, with the Hazards whose turn it is. Worked out from its number, so not walked.</summary>
    internal StormRecord StormNow
    {
        get
        {
            if (_stormNow.Number != _weather!.Number)
            {
                _stormNow = (_weather.Number, Environment.Storm!.OfNumber(_weather.Number));
            }

            return _stormNow.Storm!;
        }
    }

    /// <summary>What Storm number <paramref name="number"/> will be like.</summary>
    internal (int Strength, float WindYaw) StormAhead(int number) =>
        (Environment.Storm!.StrengthOf(number) + HarderBy(number), number == _weather!.Number ? ComingStorm.WindYaw : new StormPlan(Settings.MapSeed, number, Map?.Size ?? Settings.MapSize).WindYaw);

    /// <summary>The strength of the Storm that is on or comes next, in percent, where nobody made it worse.</summary>
    internal int StormStrength => Environment.Storm!.StrengthOf(_weather!.Number) + HarderBy(_weather.Number);

    /// <summary>The strength of that Storm at <paramref name="place"/>.</summary>
    internal int StormStrengthAt(Vector3 place) =>
        _weather!.WorseHalves.Contain(place) ? StormStrength * (100 + _weather.WorsePercent) / 100 : StormStrength;

    private WeatherState? CreateWeather() =>
        HasStorms && Mode.Weather is WeatherRecord cycle ? new WeatherState(_sides.Count, cycle.CalmSeconds * TickRate.TicksPerSecond) : null;

    internal SideWeather? WeatherOf(SideId side) => side == SideId.Neutral ? null : _weather?.Sides[(int)side];

    /// <summary>The phase as <paramref name="side"/> knows it: with a Weather Vane at work its Omen comes earlier.</summary>
    internal WeatherPhase PhaseFor(SideId side) =>
        Weather is not WeatherState weather ? WeatherPhase.Calm
            : weather.Phase == WeatherPhase.Calm && weather.TicksLeft <= TicksOf(ForecastSecondsOf(side)) ? WeatherPhase.Omen
            : weather.Phase;

    /// <summary>The seconds from now until the Storm breaks, or while it is on until it is over.</summary>
    internal float SecondsToStormOrEnd => Weather is not WeatherState weather ? 0f
        : TickRate.SecondsOf(weather.TicksLeft) + (weather.Phase == WeatherPhase.Calm ? Mode.Weather!.OmenSeconds : 0);

    /// <summary>The seconds until the Storm breaks, 0 while it is on; null where none ever comes.</summary>
    internal float? SecondsToStorm => Weather == null ? null : IsStormOn ? 0f : SecondsToStormOrEnd;

    internal bool IsVaneAtWork(BuildingState building) =>
        _weather != null && Definitions.GetBuilding(building.Definition).ForecastSeconds > 0 && IsManned(building);

    /// <summary>
    /// Puts the clock <paramref name="secondsLeft"/> before the end of a phase of Storm number <paramref name="number"/>, 0 for all of the phase:
    /// how a test, a Scenario or a screenshot stages the Weather. Nobody hears of it, and nobody goes in or out.
    /// </summary>
    public void StageWeather(WeatherPhase phase, float secondsLeft = 0f, int number = 1)
    {
        WeatherState weather = _weather ?? throw new System.InvalidOperationException("No Weather cycle in this match.");
        weather.Expect(number);
        _longerStormTicks = 0;
        weather.Turn(phase, secondsLeft > 0f ? (int)(secondsLeft * TickRate.TicksPerSecond) : TicksOf(phase));
        weather.MudTicks = phase == WeatherPhase.Storm ? MudTicksOf(weather) : 0;
        weather.Strikes = StrikesDue(weather);
        FollowWeather();
    }

    /// <summary>Says that <paramref name="side"/> came through <paramref name="storms"/> Storms with nobody left outside, for whoever stages a colony that wants to grow.</summary>
    public void StageSafeStorms(SideId side, int storms)
    {
        if (WeatherOf(side) is SideWeather state)
        {
            state.SafeStorms = storms;
        }
    }

    internal int TicksOf(WeatherPhase phase) => TickRate.TicksPerSecond * phase switch
    {
        WeatherPhase.Calm => Mode.Weather!.CalmSeconds,
        WeatherPhase.Omen => Mode.Weather!.OmenSeconds,
        _ => Mode.Weather!.StormSeconds,
    } + (phase == WeatherPhase.Storm ? _longerStormTicks : 0);

    /// <summary>One tick of the Weather, once everybody's turn is over: the clock, what the Storm does, and who the bell still has to find a place for.</summary>
    private void TickWeather()
    {
        if (Weather is not WeatherState weather)
        {
            return;
        }

        TickFires();
        TickHazards(weather);
        TickShelters(weather);
        weather.MudTicks = SimMath.Max(0, weather.MudTicks - 1);
        weather.TicksLeft--;
        if (weather.TicksLeft > 0)
        {
            return;
        }

        switch (weather.Phase)
        {
            case WeatherPhase.Calm:
                weather.Turn(WeatherPhase.Omen, TicksOf(WeatherPhase.Omen));
                break;
            case WeatherPhase.Omen:
                MeasureStorm();
                weather.Turn(WeatherPhase.Storm, TicksOf(WeatherPhase.Storm));
                weather.MudTicks = MudTicksOf(weather);
                if (_longerStormTicks > 0)
                {
                    FollowWeather();
                }

                BringRiversBack();
                CloseCoversInStorm();
                break;
            default:
                EndCycle(weather);
                break;
        }
    }

    /// <summary>
    /// The Storm is over, and with it the cycle: every Side hears how it fared, and everyone goes back to what they did. What a Side makes of a
    /// whole cycle is counted in <see cref="EndMoodCycle"/>, before the next one starts from nothing.
    /// </summary>
    private void EndCycle(WeatherState weather)
    {
        EndLodgings();
        foreach (SideId side in _sides)
        {
            SideWeather own = weather.Sides[(int)side];
            if (!IsOutOfPlay(side) && UnitCountOf(side) > 0)
            {
                bool couldHarm = CanStormHarm(side);
                own.SafeStorms += couldHarm && own.Caught.Count == 0 ? 1 : 0;
                _tickEvents.Add(new StormPassed(_tick, side, HqPlaceOf(side), weather.Number, own.Caught.Count, couldHarm));
            }

            NoteDeed(side, DeedKind.StayInTheOpen, EveryUnit().Count(unit => unit.IsAlive && own.Caught.Contains(unit.Id)));
            EndStormOfDeeds(side, own.Caught.Count);
            SoundAllClear(side, own, isStormOver: true);
            EndMoodCycle(side, own.Caught.Count);
            own.Caught.Clear();
        }

        weather.Expect(weather.Number + 1);
        _longerStormTicks = 0;
        RobCellars();
        MoveCoats();
        weather.Turn(WeatherPhase.Calm, TicksOf(WeatherPhase.Calm));
        JudgePeoples();
        BreedAnimals();
        _story?.EndCycle(this);
    }

    internal Vector3 HqPlaceOf(SideId side)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && IsHq(building))
            {
                return building.Position;
            }
        }

        return Vector3.Zero;
    }

    private void WalkWeather(IStateWalker walker)
    {
        if (_weather == null)
        {
            return;
        }

        _weather.Walk(walker);
        if (HasKnowHow)
        {
            _weather.WalkLevers(walker);
        }

        foreach (UnitState unit in EveryUnit())
        {
            bool isCalled = unit.Refuge != null;
            walker.Walk(ref isCalled);
            unit.Refuge = isCalled ? RefugeState.Walk(walker, unit.Refuge) : null;
        }
    }
}
