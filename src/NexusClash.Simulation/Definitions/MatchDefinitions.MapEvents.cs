using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Events;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks the Map events of the Match modes.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateMapEvents(MatchModeRecord mode)
    {
        if (mode.Events is not MapEventsRecord events)
        {
            return;
        }

        string owner = $"The Map events of Match mode \"{mode.Id}\"";
        foreach (CallTimesRecord times in new[] { events.Times, events.RareTimes, events.RestlessTimes })
        {
            if (times.FirstSeconds < 1 || times.EverySeconds < 1 || times.FirstCycle < 0 || times.EveryCycles < 1)
            {
                throw new ArgumentException($"{owner} come at no time.");
            }
        }

        if (events is not { DeckSize: >= 1, QuietSeconds: >= 0, ClearBeforeBellSeconds: >= 0, SmallPrizePerMille: >= 0, LargePrizePerMille: >= 0, StoryPerMille: >= 0 and <= 1000, LatestStoryStart: >= 1 } || events.Open is { IsSane: false } || (events.Open != null && mode.Stores == null))
        {
            throw new ArgumentException($"{owner} have a number that makes no sense.");
        }

        ValidatePeoples(mode, events);
        foreach (StoryRules story in events.Stories)
        {
            story.RequireSane(owner, mode);
            foreach (DefinitionId building in story.Buildings)
            {
                RequireBuilding(building, $"{owner}, with story \"{story.Id}\"");
            }

            RequireSane(story.Units.All(unit => Units.Any(known => known.Id == unit && known.Hero == null)), $"{owner}, with a unit of story \"{story.Id}\",");
        }

        HashSet<DefinitionId> named = [];
        foreach (MapEventRecord each in events.Catalogue)
        {
            string name = $"Map event \"{each.Id}\"";
            if (!named.Add(each.Id) || each.RumourSeconds < 0 || each.MostPlaces < each.LeastPlaces || each.LeastPlaces < 0 || each.StaySeconds < 1 || each.Returns < 0 || !Enum.IsDefined(each.Opens) || !Enum.IsDefined(each.Ends) || !Enum.IsDefined(each.Kind) || each.RoughWorth < 0 || each.RoughWorkers < 0 || each.RoughCost < 0)
            {
                throw new ArgumentException($"{name} of Match mode \"{mode.Id}\" is there twice or has a number that makes no sense.");
            }

            foreach (DefinitionId environment in each.Environments)
            {
                EnvironmentOrDefault(environment);
            }

            foreach (DefinitionId walker in each.Contest.Walkers)
            {
                if (!Units.Any(unit => unit.Id == walker && unit.Hero == null))
                {
                    throw new ArgumentException($"{name} sends out \"{walker}\", which is no Unit.");
                }
            }

            if (events.Open != null && each.Cards.Any())
            {
                // Match.HasCards: no mode with local stores keeps cards yet.
                throw new ArgumentException($"{name} plays a card in open country.");
            }

            each.Contest.RequireSane(name, mode);
            foreach (EventEffect effect in each.Rewards)
            {
                effect.RequireSane(name, mode);
            }

            foreach (EventEffect effect in each.Unanswered)
            {
                effect.RequireSane(name, mode);
            }
        }
    }

    private void ValidatePeoples(MatchModeRecord mode, MapEventsRecord events)
    {
        if (events.Peoples is not PeoplesRecord peoples)
        {
            return;
        }

        RequireSane(peoples.IsSane && events.Open != null && events.Grounds.All(grounds => grounds.Use != peoples.Places.Use), $"The peoples of Match mode \"{mode.Id}\"");
        HashSet<DefinitionId> named = [];
        foreach (NeutralPeopleRecord each in peoples.Catalogue)
        {
            string name = $"People \"{each.Id}\"";
            RequireSane(named.Add(each.Id) && each.Wishes.Count > 0 && each.FolkCount >= 0 && each.River is not { IsSane: false }, name);
            RequireGoods(each.Crates, name);
            RequireBuilding(each.Settlement, name);
            foreach (DefinitionId unit in each.UnitsNeeded)
            {
                RequireSane(Units.Any(known => known.Id == unit && known.Hero == null), $"{name}, which sends out \"{unit}\",");
            }

            foreach (DefinitionId environment in each.Environments)
            {
                EnvironmentOrDefault(environment);
            }

            foreach (Peoples.PeopleWish wish in each.Wishes)
            {
                wish.RequireSane(name, mode, each);
            }

            foreach (Peoples.PeopleGift gift in each.Gifts)
            {
                gift.RequireSane(name, mode, each);
            }
        }
    }
}
