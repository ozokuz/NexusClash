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
        return words == null ? string.Empty : $"{words.ClosesText}{Where(closes.Marks, words)} in {MathF.Round(closes.Seconds)}s";
    }

    /// <summary>"Lava comes in 20s: 3 of your people are in its way": what a Side is told that can still save them.</summary>
    public static string InTheWay(UnitsInTheWay there, TimedGroundDefinition? words)
    {
        ArgumentNullException.ThrowIfNull(there);
        return $"{words?.ClosedText} comes {(there.Seconds > 0 ? $"in {there.Seconds}s" : "now")}: {there.Count} of your people {(there.Count == 1 ? "is" : "are")} in its way";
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

    /// <summary>"Under water": how a building is on ground that is closed, or under something in a world without such ground.</summary>
    public static string Under(TimedGroundDefinition? words) => words == null ? "Buried" : words.Burns ? "Under lava" : "Under water";

    /// <summary>The same with when it goes on.</summary>
    public static string Stopped(TimedGroundDefinition? words) =>
        words == null ? "Buried: nobody gets in until Workers dig it out or the next Storm moves on what lies on it" : "Under water: does nothing until the ground is dry";

    /// <summary>"A dune lies on your Sawmill. Workers can dig it out": what a Side is told whose building was buried.</summary>
    public static string Buried(string building, FillDefinition? by)
    {
        ArgumentNullException.ThrowIfNull(building);
        return $"A {by?.PieceName ?? "heap"} lies on your {building}. Workers can dig it out";
    }

    private static string ChangeOf(int closed, GroundChangeView change, TimedGroundDefinition words) =>
        $"{((change.Closed & ~closed) != 0 ? words.ClosesText + Where(change.Closed & ~closed, words) : words.OpensText)} {ShockText.Clock(change.InSeconds)}";

    /// <summary>" the middle channel": which ground it is, where the marks have names.</summary>
    private static string Where(int marks, TimedGroundDefinition words)
    {
        string[] names = [.. Enumerable.Range(1, Simulation.MapGeneration.MapTerrain.MostMarks).Where(mark => words.MarkNames.Length > 0 && (marks & (1 << (mark - 1))) != 0).Select(mark => NameOf(mark, words)).Distinct()];
        return names.Length == 0 ? string.Empty : $" {string.Join(" and ", names)}";
    }

    private static string NameOf(int mark, TimedGroundDefinition words) => words.MarkNames.Length == 0 ? string.Empty : words.MarkNames[Math.Min(mark, words.MarkNames.Length) - 1];

    /// <summary>"Orange shut a gate: the lava leaves the middle channel out", for everybody.</summary>
    public static string Gate(GateMoved moved, TimedGroundDefinition? words, string side)
    {
        ArgumentNullException.ThrowIfNull(moved);
        return $"{side} {(moved.IsShut ? "shut" : "opened")} a gate of {(words == null ? "a channel" : NameOf(moved.Mark, words))}";
    }
}
