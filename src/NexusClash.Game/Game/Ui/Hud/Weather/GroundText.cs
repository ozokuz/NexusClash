using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>The words for ground that opens and closes by a clock, from what its world calls it.</summary>
public static class GroundText
{
    /// <summary>"High water": how the ground is now.</summary>
    public static string Now(GroundView ground, TimedGroundDefinition words)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(words);
        int closed = ground.Closed & ~ground.Falling;
        return !words.TurnClosed.Contains(closed) ? words.StormText : closed == words.TurnClosed.Min() ? words.OpenText : words.ClosedText;
    }

    /// <summary>"Water comes 1:20": the next change.</summary>
    public static string Next(GroundView ground, TimedGroundDefinition words)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(words);
        return ground.Ahead.Count == 0 ? string.Empty : ChangeOf(ground.Closed, ground.Ahead[0], words);
    }

    /// <summary>What it does, and the next changes one by one.</summary>
    public static string Body(GroundView ground, TimedGroundDefinition words)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(words);
        int closed = ground.Closed;
        string[] changes = new string[ground.Ahead.Count];
        for (int i = 0; i < changes.Length; i++)
        {
            GroundChangeView change = ground.Ahead[i];
            changes[i] = $"{ChangeOf(closed, change, words)}{(change.IsStorm ? $" ({words.StormText})" : string.Empty)}";
            closed = change.Closed;
        }

        return string.Join("\n", [words.Description, .. changes]);
    }

    /// <summary>What everybody is told before ground closes: "Water comes in 20s".</summary>
    public static string Warning(GroundCloses closes, TimedGroundDefinition? words)
    {
        ArgumentNullException.ThrowIfNull(closes);
        return words == null ? string.Empty : $"{words.ClosesText} in {MathF.Round(closes.Seconds)}s";
    }

    /// <summary>What a Side is told whose people were out there.</summary>
    public static string Washed(UnitsWashedAshore washed, TimedGroundDefinition? words)
    {
        ArgumentNullException.ThrowIfNull(washed);
        return $"{washed.Count} of your people {(washed.Count == 1 ? "was" : "were")} {words?.CaughtText}, hurt and without their loads";
    }

    /// <summary>What everybody is told of an island that its keel holds up, such as "An island leans: too little Crystal is left under it".</summary>
    public static string Island(TickEvent news, TimedGroundDefinition? words)
    {
        string keel = words == null ? string.Empty : GoodCatalog.GetDisplayName(new DefinitionId(words.KeelGood));
        return news switch
        {
            IslandLeans => $"An island leans: too little {keel} is left under it. Nobody can build there any more",
            IslandWillFall => $"An island has no {keel} left. It falls in the next Storm, with everything on it",
            IslandFell => "An island fell, and all that stood on it is gone",
            _ => string.Empty,
        };
    }

    /// <summary>What the sign above an island says: what is left of its keel, and what comes of that.</summary>
    public static string Sign(IslandView island, TimedGroundDefinition words)
    {
        ArgumentNullException.ThrowIfNull(words);
        string left = $"{GoodCatalog.GetDisplayName(new DefinitionId(words.KeelGood))} {island.Percent}%";
        return island.Falls ? "Falls in the next Storm" : island.Leans ? $"{left}\nLeans: no new buildings" : left;
    }

    private static string ChangeOf(int closed, GroundChangeView change, TimedGroundDefinition words) =>
        $"{((change.Closed & ~closed) != 0 ? words.ClosesText : words.OpensText)} {ShockText.Clock(change.InSeconds)}";
}
