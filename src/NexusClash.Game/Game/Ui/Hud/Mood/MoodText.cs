using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;

namespace NexusClash.Ui.Hud.Mood;

/// <summary>The words for moods, comforts and Walkouts. The names of the steps are data (<see cref="MoodStepDefinition"/>); a new kind of cause adds its line to <see cref="Of(MoodCause, MatchConfig, SideId)"/>.</summary>
public static class MoodText
{
    /// <summary>What moves the mood, in a sentence without a full stop.</summary>
    public static string Of(MoodCause cause, MatchConfig config, SideId side)
    {
        string good = cause.Good is DefinitionId id ? config.Goods.GetDisplayName(id) : string.Empty;
        return cause.Kind switch
        {
            MoodCauseKind.MoreComforts when cause.OutOf <= 0 => "People have a comfort that nobody expected yet",
            MoodCauseKind.MoreComforts => $"People have {Comforts(cause.Amount)} and expected {cause.OutOf}",
            MoodCauseKind.TooFewComforts => $"People expect {Comforts(cause.OutOf)} and have {(cause.Amount == 0 ? "none" : cause.Amount)}",
            MoodCauseKind.HabitMissing => $"No {good}, which people are used to",
            MoodCauseKind.EmptyRow => $"The shelf ran out of {good}",
            MoodCauseKind.Hungry => cause.Amount == 1 ? $"1 of {cause.OutOf} is hungry" : $"{cause.Amount} of {cause.OutOf} are hungry",
            MoodCauseKind.NeedNotMet => Need(cause, config, side),
            MoodCauseKind.Losses => $"{cause.Amount} died or were left outside in this cycle or the last. Every {cause.OutOf} cost a step",
            MoodCauseKind.LeftOutside => cause.Amount == 1 ? "The last Storm caught somebody outside" : $"The last Storm caught {cause.Amount} {(config.MoodOf(side) is { Comforts.Length: 0 } ? config.PeopleOf(side) : "people")} outside",
            MoodCauseKind.NeedMissing when config.NeedOf(side, cause.Wants) is { MissingText.Length: > 0 } need => Filled(need.MissingText, cause.Amount, cause.OutOf),
            MoodCauseKind.NeedMissing => $"{(good.Length > 0 ? good : cause.Wants)} for only {cause.Amount} of {cause.OutOf}",
            MoodCauseKind.Thanks => "People are glad of what you did in a Glade",
            MoodCauseKind.Shame => "People are ashamed of what you did in a Glade",
            MoodCauseKind.Guest => $"{(cause.Good is DefinitionId guest ? config.FindGuest(guest)?.GuestName : null) ?? "Somebody"} complains on the steps of the HQ until you finish one more home",
            MoodCauseKind.Title => "People are proud of your new title",
            MoodCauseKind.Show => "They still laugh about the show, which counts as a comfort",
            MoodCauseKind.Baths => $"Hot baths for {cause.Amount} of {cause.OutOf} people, which count as a comfort",
            MoodCauseKind.AllCaredFor => $"{config.PeopleOf(side)} have all they need",
            MoodCauseKind.UpperFloors => Homes(config, upgrade => upgrade.ComfortsExpected, "people expect {0} more"),
            MoodCauseKind.Stoves => Homes(config, upgrade => upgrade.ComfortsGiven, "they count as {0}"),
            MoodCauseKind.OldLuxury => $"{good} is the only luxury for more than a cycle, and counts {config.MoodOf(side)?.OldLuxuryHalves * 50}%",
            MoodCauseKind.DullFood => $"Nothing to eat but {good} for a whole cycle: {Comforts(config.MoodOf(side)?.DullFoodCost ?? 0)} less",
            MoodCauseKind.Rations when cause.Steps < 0 => "Short rations for everybody",
            MoodCauseKind.Rations => "A feast, until the next Omen",
            _ => cause.Kind.ToString(),
        };
    }

    /// <summary>All that moves <paramref name="mood"/>, each on a line that begins with what it does: + or −, or a dot where it only explains.</summary>
    public static string Causes(MoodView mood, MatchConfig config, SideId side) =>
        mood.Causes.Count == 0 ? "Nothing troubles anybody" : string.Join('\n', mood.Causes.Select(cause => $"{(cause.Steps > 0 ? "+" : cause.Steps < 0 ? "−" : "·")} {Of(cause, config, side)}"));

    /// <summary>What people are used to, and what they are about to get used to.</summary>
    public static string Habits(MoodView mood, MatchConfig config, MoodRecord rules)
    {
        List<string> lines = [];
        string Names(IEnumerable<ComfortView> comforts) => string.Join(", ", comforts.Select(comfort => config.Goods.GetDisplayName(comfort.Good)));
        string habits = Names(mood.Comforts.Where(comfort => comfort.IsHabit));
        string next = Names(mood.Comforts.Where(comfort => comfort is { IsHabit: false, IsHad: true } && comfort.Cycles == rules.HabitCycles - 1));
        if (habits.Length > 0)
        {
            lines.Add($"Habits, which people always expect: {habits}");
        }

        if (next.Length > 0)
        {
            lines.Add($"A habit after the next Storm: {next}");
        }

        return string.Join('\n', lines);
    }

    /// <summary>"4 people walked out. They ask for 10 Bread at your HQ, and leave for good in 5:12".</summary>
    public static string Wish(WishView wish, MatchConfig config) => wish.Good is DefinitionId good
        ? $"{People(wish.People)} walked out. They ask for {wish.Amount} {config.Goods.GetDisplayName(good)} at your HQ, and leave for good in {ShockText.Clock(wish.SecondsLeft)}"
        : $"{People(wish.People)} walked out, and you have nothing they could ask for. They leave for good in {ShockText.Clock(wish.SecondsLeft)}";

    /// <summary>What the news is for the viewer; empty for any other event.</summary>
    public static string News(TickEvent news, MatchConfig config) => news switch
    {
        PeopleWalkedOut { Good: DefinitionId good } left => $"{People(left.Count)} walked out: they stand at your HQ and ask for {left.Amount} {config.Goods.GetDisplayName(good)}",
        PeopleWalkedOut left => $"{People(left.Count)} walked out and stand at your HQ",
        WishGranted => "They got what they asked for, and go back to work",
        PeopleLeft { Joined: > 0 } gone => $"{People(gone.Count)} left you for good: {(gone.Joined == gone.Count ? "all" : gone.Joined)} of them for a rival with happier people",
        PeopleLeft gone => $"{People(gone.Count)} left you for good",
        UnitsSeized seized when config.MoodOf(seized.Side) is MoodDefinition rules => $"{seized.Count} of your {config.PeopleOf(seized.Side)} stopped on the spot: they are {rules.Steps.FirstOrDefault(step => step.SeizePercent > 0)?.DisplayName}. See in the mood panel what they lack",
        UnitsGoOn on => $"Your {config.PeopleOf(on.Side)} that had stopped go on",
        PeopleJoined joined => $"{People(joined.Count)} left {SideNames.Of(joined.From)} and came to live with you",
        _ => string.Empty,
    };

    /// <summary>The text of a need with its numbers.</summary>
    private static string Filled(string text, int have, int want) =>
        text.Replace("{Have}", $"{have}").Replace("{Want}", $"{want}").Replace("{Missing}", $"{want - have}");

    /// <summary>"Stove: with so many of them, they count as 1 comfort", for the upgrades of homes that have <paramref name="comforts"/>.</summary>
    private static string Homes(MatchConfig config, System.Func<HomeUpgradeDefinition, int> comforts, string effect)
    {
        HomeUpgradeDefinition[] made = [.. SelectionPanel.HomeText.UpgradesIn(config).Where(upgrade => comforts(upgrade) > 0)];
        return $"{string.Join(", ", made.Select(upgrade => upgrade.DisplayName))}: with so many of them, {effect.Replace("{0}", Comforts(made.Sum(comforts)))}";
    }

    public static string People(int count) => count == 1 ? "1 person" : $"{count} people";

    private static string Comforts(int count) => count == 1 ? "1 comfort" : $"{count} comforts";

    private static string Need(MoodCause cause, MatchConfig config, SideId side) => cause.Need switch
    {
        TierNeedKind.Beds => $"Beds for only {cause.Amount} of {cause.OutOf}",
        TierNeedKind.UpgradedHouses => $"Upgraded Houses: {cause.Amount}%, and your Tier needs {cause.OutOf}%",
        _ => $"Your Tier wants more: {SelectionPanel.TierText.Of(new TierNeedView(cause.Need, cause.OutOf, cause.Amount, false), config, side)}",
    };
}
