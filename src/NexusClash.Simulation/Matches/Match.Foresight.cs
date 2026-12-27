using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Simulation.Matches;

/// <summary>What a people sees ahead for the Side with its flag (<see cref="SeeAhead"/>). What it said comes true: the card it saw is drawn next, unless it can't be played any more by then.</summary>
public sealed partial class Match
{
    int IPeopleHost.CountNear(PeopleState people, SideId side, Func<BuildingRecord, bool> counts, float range)
    {
        if (!_buildingsById.TryGetValue(people.Building, out BuildingState? settlement))
        {
            return 0;
        }

        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            count += building.Side == side && building.IsAlive && !building.IsUnderConstruction && counts(Definitions.GetBuilding(building.Definition)) && DistanceToEdge(settlement, building.Position) <= range ? 1 : 0;
        }

        return count;
    }

    /// <summary>Everybody who sees ahead: peoples, and a guest who gives good advice.</summary>
    private IEnumerable<IForesees> Seers()
    {
        foreach (PeopleState people in _peoples)
        {
            yield return people;
        }

        if (_story is IForesees guest)
        {
            yield return guest;
        }
    }

    /// <summary>Looks at the card after the one that is on or next, for as long as somebody is told of it.</summary>
    private void Foresee()
    {
        foreach (IForesees seer in Seers())
        {
            if (!seer.HasListener || (seer.Foreseen is DefinitionId seen && (_event?.Event == seen || _playedEvents.Contains(seen) || !IsStillToCome(seen))))
            {
                seer.Foreseen = null;
            }

            if (seer.HasListener && seer.Foreseen == null)
            {
                int played = _playedEvents.Count + (_event != null ? 1 : 0);

                // Two that see ahead see the same.
                seer.Foreseen = Seers().FirstOrDefault(other => other.Foreseen != null && other.ForeseenAs == played)?.Foreseen;
                MapEventRecord? step = StepOfStory(played);
                seer.Foreseen ??= step != null && step.Id != _event?.Event ? step.Id : _deck.OrderByDescending(IsBack).FirstOrDefault(card => card.Id != _event?.Event && MayCome(card) && card.Contest.CanOpen(this))?.Id;
                seer.ForeseenAs = played;
            }
        }
    }

    /// <summary>False for a step of the story that something done since then has replaced by another.</summary>
    private bool IsStillToCome(DefinitionId card) => _storyRules == null || _story!.Next == card || !_storyRules.Later.Contains(card);

    /// <summary>1 for a card that somebody was told comes now, -1 for one that was foretold for later, when what should come before it is planned anew; 0 for all others.</summary>
    private int TurnOf(MapEventRecord card)
    {
        foreach (IForesees seer in Seers())
        {
            if (seer.Foreseen == card.Id)
            {
                return seer.ForeseenAs <= _playedEvents.Count ? 1 : -1;
            }
        }

        return 0;
    }
}
