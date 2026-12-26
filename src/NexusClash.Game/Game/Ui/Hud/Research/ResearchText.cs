using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Research;

/// <summary>What the HUD says of research, in words.</summary>
public static class ResearchText
{
    /// <summary>What is going on with a technology, for the panel below the tree.</summary>
    public static string Of(TechnologyStatus status, TechnologyRecord technology, ResearchNotesView notes, ResearchTree tree, SideId side, MatchConfig config) => status.State switch
    {
        TechnologyState.Known => "You know this",
        TechnologyState.Studied when status.Knowledge >= status.Price => "Studied to the end: it waits for its Goods",
        TechnologyState.Studied when status.PerMinute > 0f => $"Being studied, ready in about {Minutes((status.Price - status.Knowledge) / status.PerMinute)}",
        TechnologyState.Studied => "Nobody gets on with it now",
        TechnologyState.NeedsTier => $"Needs {config.TierNameOf(side, technology.Tier)}",
        TechnologyState.NeedsOther => $"Needs {Names(tree, Numbers(tree.NeedsOf(tree.NumberOf(technology.Id) ?? 0, notes.Shown).Except(notes.Known)), config)}",
        _ when status.Place > 0 => $"{Ordinal(status.Place)} in the queue",
        TechnologyState.Begun => "Begun, and put aside",
        _ => "Ready to be studied",
    };

    /// <summary>What a Study Hall does now, for its Info card.</summary>
    public static string OfHall(StudyView? study, ResearchTree tree, MatchConfig config)
    {
        if (study == null)
        {
            return "Nothing to study: pick a technology";
        }

        TechnologyRecord technology = tree[study.Technology];
        string name = $"{config.TechnologyNameOf(technology.Id)}: {Amount(study.Knowledge)} of {technology.Knowledge} Knowledge";
        return study.Knowledge >= technology.Knowledge ? $"{name}, waits for its Goods"
            : study.PerMinute > 0f ? $"{name}, {study.PerMinute:0.#} a minute"
            : $"{name}, stands still";
    }

    /// <summary>What a notice says of <paramref name="news"/>.</summary>
    public static string News(TickEvent news, MatchConfig config, bool isMine) => news switch
    {
        TechnologyFinished finished when isMine && finished.Technology is DefinitionId own => $"You know {config.TechnologyNameOf(own)} now",
        TechnologyFinished { Technology: DefinitionId named } finished => $"{SideNames.Of(finished.Side)} has learned {config.TechnologyNameOf(named)}",
        TechnologyFinished finished => $"{SideNames.Of(finished.Side)} has learned something: {finished.Branch}, {config.TierNameOf(finished.Side, finished.Tier)}",
        StudyBegan began when !isMine => $"{SideNames.Of(began.Side)} has begun to study {config.TechnologyNameOf(began.Technology)}",
        PitFellIn when isMine => "Your Deep Pit has fallen in. Nobody can dig there again",
        PostTaken taken when isMine => $"{SideNames.Of(taken.By)} has taken one of your Waystations",
        PostTaken taken => $"{SideNames.Of(taken.By)} has taken a Waystation of {SideNames.Of(taken.Side)}",
        DriveInDanger { HasCracked: true } when isMine => "Your Boiler House has cracked. Get everyone away from it",
        DriveInDanger { HasCracked: true } danger => $"{SideNames.Of(danger.Side)}'s Boiler House has cracked",
        DriveInDanger when isMine => "The Storm turns your Great Wheel too fast. Lock it",
        DriveInDanger danger => $"{SideNames.Of(danger.Side)}'s Great Wheel runs wild",
        StudiesLost lost => $"{(isMine ? "You" : SideNames.Of(lost.Side))} lost all notes on {(lost.Count == 1 ? "a technology" : $"{lost.Count} technologies")} with that building",
        _ => string.Empty,
    };

    /// <summary>The names of <paramref name="numbers"/>, "Swing Crews and Waystations".</summary>
    public static string Names(ResearchTree tree, IEnumerable<int> numbers, MatchConfig config)
    {
        string[] names = [.. numbers.Select(number => config.TechnologyNameOf(tree[number].Id))];
        return names.Length < 2 ? names.FirstOrDefault() ?? string.Empty : $"{string.Join(", ", names[..^1])} and {names[^1]}";
    }

    public static IEnumerable<int> Numbers(TechnologySet set)
    {
        for (int number = 0; number < TechnologySet.Most; number++)
        {
            if (set.Contains(number))
            {
                yield return number;
            }
        }
    }

    /// <summary>Knowledge in whole points: one that lacks a bit isn't there yet.</summary>
    public static int Amount(float knowledge) => Mathf.FloorToInt(knowledge + 0.001f);

    private static string Minutes(float minutes) => minutes < 1f ? $"{Mathf.CeilToInt(minutes * 60f)} s" : $"{Mathf.CeilToInt(minutes)} min";

    private static string Ordinal(int place) => place switch { 1 => "Next", 2 => "2nd", 3 => "3rd", _ => $"{place}th" };
}
