using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>The words for the patience all Sides share.</summary>
public static class PatienceText
{
    /// <summary>What everybody is told when it sinks past a mark, and when it is at 0.</summary>
    public static string Sank(PatienceSank sank, PatienceDefinition? words)
    {
        ArgumentNullException.ThrowIfNull(sank);
        return words == null ? string.Empty : sank.Mark == 0 ? words.ShakeText : $"{words.DisplayName} is down to {sank.Mark}";
    }

    /// <summary>"You gave 10 Grain".</summary>
    public static string Given(PatienceGiven given, MatchConfig config, string who)
    {
        ArgumentNullException.ThrowIfNull(given);
        return $"{who} gave {given.Amount} {NameOf(given.Good, config)}";
    }

    /// <summary>What <paramref name="side"/> did so far: "took 120 Ore and 40 Wood (-3), gave 10 Grain (+2)".</summary>
    public static string DeedsOf(PatienceView patience, SideId side, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(patience);
        List<string> parts = [];
        foreach ((PatienceDeed kind, string verb) in new[] { (PatienceDeed.Took, "took"), (PatienceDeed.Gave, "gave"), (PatienceDeed.Planted, "planted") })
        {
            PatienceDeedView[] own = [.. patience.Deeds.Where(deed => deed.Side == side && deed.Kind == kind)];
            if (own.Length > 0)
            {
                parts.Add($"{verb} {string.Join(", ", own.Select(deed => deed.Good is DefinitionId good ? $"{deed.Amount} {NameOf(good, config)}" : $"{deed.Amount}"))} ({own.Sum(deed => deed.Points):+0;-0;0})");
            }
        }

        return parts.Count == 0 ? "nothing so far" : string.Join("; ", parts);
    }

    /// <summary>"Give 10 Grain (+2)", with what it counts for among so many Sides.</summary>
    public static string Give(PatienceCare care, int sides, MatchConfig config) => $"Give {care.Amount} {NameOf(care.Good, config)} (+{PatienceRecord.ShareOf(care.Points, sides):0.#})";

    private static string NameOf(DefinitionId good, MatchConfig config) => MatchConfig.DisplayNameOf(good, config);
}
