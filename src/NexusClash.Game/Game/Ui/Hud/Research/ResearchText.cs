using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Research;

/// <summary>What the HUD says of research, in words.</summary>
public static class ResearchText
{
    /// <summary>What is going on with a technology, for the panel below the tree. With <paramref name="isMine"/> it speaks to the player whose it is, else of <paramref name="side"/>.</summary>
    public static string Of(TechnologyStatus status, TechnologyRecord technology, ResearchNotesView notes, ResearchTree tree, SideId side, bool isMine, MatchConfig config) => status.State switch
    {
        TechnologyState.Known => "Known",
        TechnologyState.Studied when status.Knowledge >= status.Price => "Studied to the end: it waits for its Goods",
        TechnologyState.Studied when status.PerMinute > 0f => $"Being studied, ready in about {Minutes((status.Price - status.Knowledge) / status.PerMinute)}",
        TechnologyState.Studied => "Nobody gets on with it now",
        TechnologyState.Closed => ClosedText(tree, notes, status.Note.Technology, isMine ? "you" : SideNames.Of(side), config),
        TechnologyState.NeedsTier => $"Needs {config.TierNameOf(side, technology.Tier)}",
        TechnologyState.NeedsOther => $"Needs {Names(tree, Numbers(tree.NeedsOf(tree.NumberOf(technology.Id) ?? 0, notes.Shown).Except(notes.Known)), config)}",
        _ when status.Place > 0 => $"{Ordinal(status.Place)} in the queue",
        TechnologyState.Begun => "Begun, and put aside",
        _ => "Ready to be studied",
    };

    /// <summary>What a fork asks of whoever begins with <paramref name="number"/>, to follow what it needs; empty when there is none, or it is behind the Side.</summary>
    public static string ForkOf(ResearchTree tree, ResearchNotesView notes, int number, MatchConfig config) =>
        tree.OtherWayOf(number) is int other && notes.Shown.Contains(other) && !notes.OutOfReach.Contains(number) && !notes.OutOfReach.Contains(other)
            ? $". A fork: this or {config.TechnologyNameOf(tree[other].Id)}, never both" : string.Empty;

    /// <summary>What makes a technology cheaper or faster for its Side, or did: its Breakthrough, Hearsay, and that it is old.</summary>
    public static string CheaperBy(TechnologyStatus status, TechnologyRecord technology, TechnologyDefinition? authored, int tier, bool isMine, MatchConfig config)
    {
        if (status.State is TechnologyState.Known or TechnologyState.Closed || config.Research is not ResearchDefinition rules)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (status.IsBroken)
        {
            lines.Add(isMine ? "You have its Breakthrough" : "Its Breakthrough is made");
        }
        else if (status is { Goal: > 0, Note.Deed: int deed })
        {
            string text = authored != null && deed < authored.Breakthrough.Length ? authored.Breakthrough[deed].Describe() : string.Empty;
            string done = technology.Breakthrough[deed].Span == DeedSpan.Held ? $"{status.Note.Progress} of {status.Goal} s" : $"{status.Note.Progress} of {status.Goal}";
            lines.Add($"Breakthrough, {rules.BreakthroughPerMille / 10f:0.#}% off what is left to pay: {text} ({done})");
        }

        if (rules.Hearsay is HearsayDefinition hearsay && (status.Note.HeardFrom > 0 || status.Note.SecondsWatched > 0))
        {
            string heard = status.Note.HeardFrom > 0 ? $"Hearsay or a paper from {(status.Note.HeardFrom == 1 ? "another Side" : $"{status.Note.HeardFrom} Sides")}" : string.Empty;
            string watched = status.Note.SecondsWatched > 0 ? $"{(heard.Length > 0 ? ", watching one more" : "Hearsay: watching what another Side has of it")} ({status.Note.SecondsWatched} of {hearsay.Seconds} s)" : string.Empty;
            lines.Add(heard + watched);
        }

        if (rules.OldAfterTiers > 0 && tier - technology.Tier >= rules.OldAfterTiers)
        {
            lines.Add($"Old news to {(isMine ? "your" : "this")} colony: studied at {rules.OldSpeedPerMille / 1000f:0.#} times the pace");
        }

        return string.Join("\n", lines);
    }

    /// <summary>What a Study Hall does now, for its Info card. <paramref name="notes"/> are those of its Side.</summary>
    public static string OfHall(StudyView? study, ResearchTree tree, ResearchNotesView? notes, MatchConfig config)
    {
        if (study == null || notes == null)
        {
            return "Nothing to study: pick a technology";
        }

        TechnologyRecord technology = tree[study.Technology];
        int price = notes.Of(tree, study.Technology).Price;
        string name = $"{config.TechnologyNameOf(technology.Id)}: {Amount(study.Knowledge)} of {price} Knowledge";
        return study.Knowledge >= price ? $"{name}, waits for its Goods"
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
        BreakthroughMade made => $"{(isMine ? "A Breakthrough" : $"{SideNames.Of(made.Side)} has a Breakthrough")}: {config.TechnologyNameOf(made.Technology)} costs {(isMine ? "you " : string.Empty)}less now",
        HearsayGained gained when isMine => $"Hearsay from {SideNames.Of(gained.From)}: {config.TechnologyNameOf(gained.Technology)} costs you less now",
        PitFellIn { WentCold: true } when isMine => "Your Everburning Furnace went cold and cracked",
        PitFellIn when isMine => "Your Deep Pit has fallen in. Nobody can dig there again",
        GroundStruck when isMine => "Your Sounding Line has struck the ground, and everybody heard it",
        GroundStruck when news.Side != SideId.Neutral => $"{SideNames.Of(news.Side)}'s Sounding Line has struck the ground",
        GroundStruck => "Somebody is striking the ground over there",
        BorderCrossed { IsFirst: true } crossed => $"Fighters of {SideNames.Of(crossed.By)} have crossed {(isMine ? "your" : $"{SideNames.Of(crossed.Side)}'s")} border first",
        BorderCrossed crossed => $"{(crossed.IsArmed ? "Fighters" : "People")} of {SideNames.Of(crossed.By)} have crossed {(isMine ? "your" : $"{SideNames.Of(crossed.Side)}'s")} border",
        LevyCalled levy when isMine => $"The bell rings: {levy.Count} Workers have taken up arms",
        LevyCalled => $"{SideNames.Of(news.Side)} has rung the bell: its Workers take up arms",
        RockBlownUp when isMine => "Your charge went off: the rock is gone",
        RockBlownUp blast => $"{SideNames.Of(blast.Side)} has blown up a rock: there is a new way through",
        PostTaken taken when isMine => $"{SideNames.Of(taken.By)} has taken one of your Waystations",
        PostTaken taken => $"{SideNames.Of(taken.By)} has taken a Waystation of {SideNames.Of(taken.Side)}",
        DriveInDanger { HasCracked: true } when isMine => "Your Boiler House has cracked. Get everyone away from it",
        DriveInDanger { HasCracked: true } danger => $"{SideNames.Of(danger.Side)}'s Boiler House has cracked",
        DriveInDanger when isMine => "The Storm turns your Great Wheel too fast. Lock it",
        DriveInDanger danger => $"{SideNames.Of(danger.Side)}'s Great Wheel runs wild",
        TestHeard heard when !isMine => heard.Good is DefinitionId good ? $"{SideNames.Of(heard.Side)} tests {config.Goods.GetDisplayName(good)}" : $"You hear {SideNames.Of(heard.Side)} testing something",
        StatecraftNews about => SelectionPanel.StatecraftText.News(about, isMine, config),
        CartTaken taken => $"{SideNames.Of(taken.By)} has taken {(isMine ? "one of your Carts" : $"a Cart of {SideNames.Of(taken.Side)}")}",
        EarNews ear when isMine => SelectionPanel.StatecraftText.News(ear),
        KnowledgeGained gained when isMine => Gained(gained, config),
        StudiesLost lost => $"{(isMine ? "You" : SideNames.Of(lost.Side))} lost all notes on {(lost.Count == 1 ? "a technology" : $"{lost.Count} technologies")} with that building",
        _ => string.Empty,
    };

    private static string Gained(KnowledgeGained gained, MatchConfig config)
    {
        string name = gained.Technology is DefinitionId technology ? config.TechnologyNameOf(technology) : string.Empty;
        return gained.Source switch
        {
            KnowledgeSource.PaperCopied => $"A paper on {name} is written",
            KnowledgeSource.PaperRead => $"Your people have read a paper on {name}: it costs you less now",
            KnowledgeSource.SamplesFound => $"Your laboratory has found {gained.Amount} samples. Have them carried to a Study Hall",
            KnowledgeSource.Omen => $"Your Observatory has watched the Omen: {gained.Amount} Knowledge",
            KnowledgeSource.Storm => $"Your Observatory has watched the Storm: {gained.Amount} Knowledge",
            KnowledgeSource.Explained => $"{name} was explained to you: {gained.Amount} Knowledge",
            KnowledgeSource.Found => $"What your people found there is worth {gained.Amount} Knowledge",
            KnowledgeSource.SavedByCopy => $"Your notes on {(gained.Amount == 1 ? "a technology" : $"{gained.Amount} technologies")} are safe: a copy was in the Archive Vault",
            _ => string.Empty,
        };
    }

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

    /// <summary>Why a technology is closed: by the other way at its own fork, or as it needs one that is.</summary>
    private static string ClosedText(ResearchTree tree, ResearchNotesView notes, int number, string who, MatchConfig config) =>
        tree.OtherWayOf(number) is int other && notes.Shown.Contains(other) && !notes.OutOfReach.Contains(other)
            ? $"Closed for good: {who} went for {config.TechnologyNameOf(tree[other].Id)}"
            : $"Closed for good: it needs {Names(tree, Numbers(tree.NeedsOf(number, notes.Shown).And(notes.OutOfReach)), config)}";

    /// <summary>Knowledge in whole points: one that lacks a bit isn't there yet.</summary>
    public static int Amount(float knowledge) => Mathf.FloorToInt(knowledge + 0.001f);

    private static string Minutes(float minutes) => minutes < 1f ? $"{Mathf.CeilToInt(minutes * 60f)} s" : $"{Mathf.CeilToInt(minutes)} min";

    private static string Ordinal(int place) => place switch { 1 => "Next", 2 => "2nd", 3 => "3rd", _ => $"{place}th" };
}
