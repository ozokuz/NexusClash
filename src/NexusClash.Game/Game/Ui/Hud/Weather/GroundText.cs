using System;
using System.Linq;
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
        return !words.TurnClosed.Contains(ground.Closed) ? words.StormText : ground.Closed == words.TurnClosed.Min() ? words.OpenText : words.ClosedText;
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
    public static string Washed(UnitsWashedAshore washed)
    {
        ArgumentNullException.ThrowIfNull(washed);
        return $"{washed.Count} of your people {(washed.Count == 1 ? "was" : "were")} washed ashore, hurt and without their loads";
    }

    private static string ChangeOf(int closed, GroundChangeView change, TimedGroundDefinition words) =>
        $"{((change.Closed & ~closed) != 0 ? words.ClosesText : words.OpensText)} {ShockText.Clock(change.InSeconds)}";
}
