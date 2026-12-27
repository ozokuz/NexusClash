using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What goes on in a Glade again and again (<see cref="Events.Effects.Repeat"/>), and what mostly does: a song, a call, a toll. Whom something called is an errand like any other at a Glade (Match.GladeWork.cs), so an Order ends it.
/// </summary>
public sealed partial class Match
{
    void IEventHost.Repeat(ContestResult result, Repeat repeat)
    {
        if (result.Glade is GladeState glade)
        {
            int number = RepeatsIn(glade).IndexOf(repeat);
            long next = repeat.On switch
            {
                BeatKind.Seconds => _tick + TicksOf(repeat.EverySeconds),
                BeatKind.StormStart => (_weather?.Number ?? 0) + (IsStormOn ? 1 : 0),
                _ => _weather?.Number ?? 0,
            };
            glade.Beats.Add(new GladeBeat(number, result.Winners.FirstOrDefault(SideId.Neutral), next, repeat.Times > 0 ? repeat.Times : -1));
        }
    }

    void IEventHost.EndRepeats(ContestResult result)
    {
        if (result.Glade is GladeState glade)
        {
            glade.Beats.Clear();
            LetGo(glade);
        }
    }

    private List<Repeat> RepeatsIn(GladeState glade) => [.. ContentOf(glade).AllEffects.OfType<Repeat>()];

    private void TickBeats(GladeState glade)
    {
        // One that comes may end the others, or begin new ones.
        foreach (GladeBeat beat in glade.Beats.Count == 0 ? [] : glade.Beats.ToArray())
        {
            int index = glade.Beats.IndexOf(beat);
            if (index < 0)
            {
                continue;
            }

            Repeat repeat = RepeatsIn(glade)[beat.Number];
            if (!IsDue(repeat.On, beat.Next))
            {
                continue;
            }

            if (beat.Left == 1)
            {
                glade.Beats.RemoveAt(index);
            }
            else
            {
                long next = repeat.On switch
                {
                    BeatKind.Seconds => _tick + TicksOf(repeat.EverySeconds),
                    BeatKind.StormStart => _weather!.Number + 1,
                    _ => _weather!.Number,
                };
                glade.Beats[index] = beat with { Next = next, Left = beat.Left < 0 ? beat.Left : beat.Left - 1 };
            }

            ApplyInGlade(glade, repeat.Parts, beat.Winner == SideId.Neutral ? null : beat.Winner);
        }
    }

    private bool IsDue(BeatKind on, long next) => on switch
    {
        BeatKind.Seconds => _tick >= next,
        BeatKind.StormStart => _weather is { Phase: WeatherPhase.Storm } storm && storm.Number >= next,
        _ => _weather is WeatherState weather && weather.Number > next,
    };

    void IEventHost.AskGoods(ContestResult result, AskGoods asked)
    {
        if (result.Glade is not GladeState glade || result.Winners.FirstOrDefault(SideId.Neutral) is not (not SideId.Neutral and SideId side))
        {
            return;
        }

        GoodAmount price = new(asked.Good ?? MostOf(side), asked.Amount);
        bool isPaid = !IsOutOfPlay(side) && Goods.TryCharge(side, GoodsContext.SideWide, price.Good, price.Amount);
        _tickEvents.Add(new GladeAsked(_tick, side, glade.Position, glade.Id, price.Good, price.Amount, isPaid));
        if (!isPaid)
        {
            ApplyInGlade(glade, asked.Otherwise, side);
        }
    }

    /// <summary>What <paramref name="side"/> has most of.</summary>
    private DefinitionId MostOf(SideId side) => Definitions.Goods.MaxBy(good => Goods.Available(side, GoodsContext.SideWide, good.Id))!.Id;

    void IEventHost.Sing(ContestResult result, Sing song)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        SideId spared = song.SparesWinner ? result.Winners.FirstOrDefault(SideId.Neutral) : SideId.Neutral;
        bool Hears(SideId side) => side != SideId.Neutral && (spared == SideId.Neutral || !AreAllies(side, spared));
        float reach = ((glade.Screen.Cells * 0.5f) + song.Cells + SimMath.Min(song.Most, song.Grows * glade.Verses)) * BuildGrid.CellSize;
        glade.Verses += song.Grows > 0 ? 1 : 0;
        foreach (UnitState unit in _units)
        {
            if (Hears(unit.Side) && unit is { CanBeHit: true, Battery: null, Hero: null } && SimMath.DistanceSquared(unit.Position, glade.Position) <= reach * reach)
            {
                unit.Conditions.Give(new UnitCondition(UnitConditionKind.Stunned, song.Seconds), unit.Side);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (Hears(building.Side) && building.IsOperational && !IsCamp(building.Definition) && DistanceToEdge(building, glade.Position) <= reach && Definitions.GetUnit(WorkerOf(building.Side)).Battery == null)
            {
                HoldUp(building.Id, _tick + TicksOf(song.Seconds));
            }
        }
    }

    /// <summary>The Worker of the Faction of <paramref name="side"/>, as it opens with.</summary>
    private DefinitionId WorkerOf(SideId side) => FactionOf(side).OpeningUnits.First(opening => Definitions.GetUnit(opening.Unit) is { Gathering: not null, Hero: null }).Unit;

    void IEventHost.CallWorker(ContestResult result, Whose whose)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        foreach (SideId side in SidesOf(result, whose))
        {
            IEnumerable<UnitState> free = _units.Where(unit => unit.Side == side && CanWorkAtGlade(unit) && unit is { CanWork: true, Protest: null, Hurt: null, Refuge: null, NeedTrip: null } && !IsAwayForItself(unit) && !IsAtGlade(unit.Id));
            foreach (UnitState unit in free.OrderBy(unit => SimMath.DistanceSquared(unit.Position, glade.Position)).ThenBy(unit => unit.Id.Value).Take(3).ToArray())
            {
                if (SendToGlade(unit, new GladeErrand(unit.Id, side, glade.Id, GladeErrandKind.Called, -1, 0, 0), MiddleOf(glade)) == Orders.OrderRejection.None)
                {
                    break;
                }
            }
        }
    }

    /// <summary>What stands in the middle, or its ground when nothing does.</summary>
    private Navigation.NavFootprint MiddleOf(GladeState glade) => CentreOf(glade) ?? new Navigation.NavFootprint(glade.Position, new System.Numerics.Vector2(1f));

    private void TickCalled(UnitState unit, GladeState glade)
    {
        if (!IsAtGround(unit, MiddleOf(glade), unit.Mover.IsMoving ? 0f : GladeRules!.ForceReach) && StepTowards(unit, MiddleOf(glade)) == null)
        {
            FinishGladeErrand(unit);
        }
    }

    /// <summary>Whom <paramref name="glade"/> called may go home.</summary>
    private void LetGo(GladeState glade)
    {
        foreach (GladeErrand errand in _gladeErrands.FindAll(errand => errand.Kind == GladeErrandKind.Called && errand.Glade == glade.Id))
        {
            UnitState unit = _unitsById[errand.Unit];
            FinishGladeErrand(unit);
            SendHome(unit);
        }
    }
}
