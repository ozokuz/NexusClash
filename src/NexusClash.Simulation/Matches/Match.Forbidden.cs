using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What Forbidden Glades do that no other does (<see cref="IEventHost"/>). When one opens, everybody hears of it and of what is inside.</summary>
public sealed partial class Match
{
    /// <summary>The Storms that are harder than their turn, in the order it came to that.</summary>
    private readonly List<StormChange> _stormChanges = [];

    /// <summary>What <see cref="_stormChanges"/> add to the strength of Storm number <paramref name="number"/>, in percent.</summary>
    private int HarderBy(int number)
    {
        int steps = 0;
        foreach (StormChange change in _stormChanges)
        {
            steps += change.Storm == number ? change.Steps : 0;
        }

        return steps * Environment.Storm!.StepPercent;
    }

    /// <summary>Everybody hears of a Forbidden Glade as it opens.</summary>
    private void TellOfForbidden(GladeState glade)
    {
        if (glade.Danger != GladeDanger.Forbidden)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            glade.NoteNamed(side);
            glade.NoteOpenTo(side);
        }
    }

    void IEventHost.HardenStorm(int steps)
    {
        if (_weather is WeatherState weather)
        {
            _stormChanges.Add(new StormChange(weather.Number + (IsStormOn ? 1 : 0), steps));
        }
    }

    void IEventHost.GiveHomeGoods(ContestResult result, int perMille)
    {
        if (result.Winners.Any())
        {
            GoodAmounts goods = FactionOf(result.Winners.First()).OpeningGoods;
            ((IEventHost)this).GiveGoods(result, [.. goods.Select(good => good with { Amount = (int)((long)good.Amount * perMille / 1000) })]);
        }
    }

    void IEventHost.FoundBase(ContestResult result, int homes)
    {
        if (result.Glade is not GladeState glade || !result.Winners.Any())
        {
            return;
        }

        SideId side = result.Winners.First();
        ((IEventHost)this).ClearMiddle(result);
        BuildingRecord hq = Definitions.GetBuilding(FactionOf(side).Hq);
        BuildingRecord? home = FactionOf(side).Buildings.Select(Definitions.GetBuilding).FirstOrDefault(building => building is { Housing: > 0, IsHq: false });
        foreach (BuildingRecord building in Enumerable.Repeat(home, homes).Prepend(hq).OfType<BuildingRecord>())
        {
            if (FindRoomNear(glade.Position, building, nearest: 0) is BuildPlacement place)
            {
                CreateBuilding(side, building, place, underConstruction: false);
            }
        }
    }

    private void WalkForbidden(IStateWalker walker)
    {
        WalkList<StormChange>(walker, _stormChanges, change => StormChange.Walk(walker, change));
        WalkCourt(walker);
        WalkList<StoppedTime>(walker, _stoppedTimes, stopped => StoppedTime.Walk(walker, stopped));
        walker.Walk(ref _toldOfRelics);
        walker.Walk(ref _longerStormTicks);
        WalkList<Sleeper>(walker, _sleepers, sleeper => Sleeper.Walk(walker, sleeper));
        WalkList<GiantWalk>(walker, _giants, giant => GiantWalk.Walk(walker, giant));
        WalkList<LooseStar>(walker, _looseStars, star => LooseStar.Walk(walker, star));
        WalkList<PassedStar>(walker, _passedStars, star => PassedStar.Walk(walker, star));
    }
}
