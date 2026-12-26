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

        if (events is not { DeckSize: >= 1, QuietSeconds: >= 0, ClearBeforeBellSeconds: >= 0, SmallPrizePerMille: >= 0, LargePrizePerMille: >= 0 } || events.Open is { IsSane: false } || (events.Open != null && mode.Stores == null))
        {
            throw new ArgumentException($"{owner} have a number that makes no sense.");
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
}
