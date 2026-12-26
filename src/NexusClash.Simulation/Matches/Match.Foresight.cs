using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Simulation.Matches;

/// <summary>What a people sees ahead for the Side with its flag (<see cref="SeeAhead"/>). What it said comes true: the card it saw is drawn next, unless it can't be played any more by then.</summary>
public sealed partial class Match
{
    int IPeopleHost.CountNear(PeopleState people, SideId side, ValueList<DefinitionId> kinds, float range)
    {
        if (!_buildingsById.TryGetValue(people.Building, out BuildingState? settlement))
        {
            return 0;
        }

        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            count += building.Side == side && building.IsAlive && !building.IsUnderConstruction && kinds.Contains(building.Definition) && DistanceToEdge(settlement, building.Position) <= range ? 1 : 0;
        }

        return count;
    }

    /// <summary>Looks at the card after the one that is on or next, for as long as somebody is told of it.</summary>
    private void Foresee()
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Gift<SeeAhead>() == null)
            {
                continue;
            }

            if (people.Flag == null || (people.Foreseen is DefinitionId seen && (_event?.Event == seen || _playedEvents.Contains(seen) || !IsStillToCome(seen))))
            {
                people.Foreseen = null;
            }

            if (people.Flag != null && people.Foreseen == null)
            {
                MapEventRecord? step = StepOfStory(_playedEvents.Count + (_event != null ? 1 : 0));
                people.Foreseen = step != null && step.Id != _event?.Event ? step.Id : _deck.OrderByDescending(IsBack).FirstOrDefault(card => card.Id != _event?.Event && MayCome(card) && card.Contest.CanOpen(this))?.Id;
                people.ForeseenAs = _playedEvents.Count + (_event != null ? 1 : 0);
            }
        }
    }

    /// <summary>False for a step of the story that something done since then has replaced by another.</summary>
    private bool IsStillToCome(DefinitionId card) => _storyRules == null || _story!.Next == card || !_storyRules.Later.Contains(card);

    /// <summary>1 for a card that somebody was told comes now, -1 for one that was foretold for later, when what should come before it is planned anew; 0 for all others.</summary>
    private int TurnOf(MapEventRecord card)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Foreseen == card.Id)
            {
                return people.ForeseenAs <= _playedEvents.Count ? 1 : -1;
            }
        }

        return 0;
    }
}
