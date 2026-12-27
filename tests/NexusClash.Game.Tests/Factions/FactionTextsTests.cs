using System.Linq;
using GdUnit4;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Glades;
using NexusClash.Glades.Parts;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Contests;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Factions;

/// <summary>Every shipped Faction has the texts the Faction picker and the Field Guide show; one without them fails here.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FactionTextsTests
{
    [TestCase]
    public void EveryShippedFactionHasTheTextsOfTheFactionPickerAndTheFieldGuide()
    {
        string problems = string.Join("\n", MatchConfig.AvailableFactions
            .SelectMany(faction => FactionTexts.Problems(faction, BuildingCatalog.Default, UnitCatalog.Default)));

        AssertThat(problems).IsEmpty();
    }

    [TestCase]
    public void AFactionWithoutTheTextsFailsForEachOfThem()
    {
        FactionDefinition clankers = MatchConfig.AvailableFactions[0];
        using FactionDefinition silent = new() { Id = "silent", DisplayName = "Silent", Buildings = clankers.Buildings };

        AssertThat(FactionTexts.Problems(silent, BuildingCatalog.Default, UnitCatalog.Default).Count).IsEqual(4);
    }

    [TestCase]
    public void AShippedTextFindsEveryNumberItNamesInItsData()
    {
        string[] texts =
        [
            .. UnitCatalog.Default.All.Select(unit => unit.Describe()),
            .. UnitCatalog.Default.All.SelectMany(unit => unit.Abilities).Select(ability => ability.Describe()),
            .. BuildingCatalog.Default.All.Select(building => building.Describe()),
            .. MatchConfig.AvailableFactions.Select(faction => DataText.Fill(faction.GuidePage!.Body, faction)),
            .. MatchConfig.AvailableFactions.SelectMany(faction => faction.Rules).SelectMany(rule => rule.Statuses.Select(rule.Describe)),
            .. MatchConfig.AvailableFactions.SelectMany(faction => faction.Rules).SelectMany(rule => rule.Subjects).Select(subject => subject.Describe()),
        ];

        AssertThat(string.Join("\n", texts.Where(text => text.Contains('{')))).IsEmpty();
    }

    [TestCase]
    public void AShippedTextOfTheWildsFindsEveryNumberItNamesInItsData()
    {
        MapEventDefinition[] events = [.. MatchConfig.AvailableModes.SelectMany(mode => mode.Events?.Catalogue ?? [])];
        NeutralPeopleDefinition[] peoples = [.. MatchConfig.AvailableModes.SelectMany(mode => mode.Events?.Peoples?.Catalogue ?? [])];
        GladesDefinition[] glades = [.. MatchConfig.AvailableModes.Select(mode => mode.Glades).OfType<GladesDefinition>()];
        GladePartsDefinition[] parts = [.. glades.Select(each => each.Parts).OfType<GladePartsDefinition>()];
        string[] texts =
        [
            .. events.SelectMany(each => new[] { each.RumourText, each.TaskText, each.PrizeText, each.NobodyText }.Select(each.Fill)),
            .. events.Select(each => each.Contest).OfType<FieldContestDefinition>().SelectMany(contest => contest.Answers.SelectMany(answer => new[] { answer.Title, answer.Text, answer.Hint }).Select(text => DataText.Fill(text, contest))),
            .. peoples.SelectMany(people => people.Wishes.SelectMany(wish => new[] { wish.Text, wish.GrudgeText }).Concat(people.Gifts.Select(gift => gift.Text)).Append(people.Description).Select(people.Fill)),
            .. glades.SelectMany(each => each.Choices).Select(choice => choice.Describe()),
            .. glades.SelectMany(each => each.Catalogue).Select(glade => glade.DescribeClock()),
            .. glades.SelectMany(each => each.Covers).SelectMany(cover => cover.Openings).Select(opening => opening.Describe()),
            // The card puts the name of the Choice in.
            .. parts.SelectMany(each => each.Tenants.Cast<GladePartDefinition>().Concat(each.Twists)).Select(part => part.Describe().Replace("{Choice}", "")),
            .. parts.SelectMany(each => each.Twists).SelectMany(twist => new[] { twist.GentleText, twist.RudeText }.Select(text => DataText.Fill(text, twist))),
        ];

        AssertThat(string.Join("\n", texts.Where(text => text.Contains('{')))).IsEmpty();
    }

    [TestCase]
    public void ATextShowsTheNumbersOfItsDataAsPlainOnesAndAsPercentages()
    {
        using LeadBeastsDefinition beasts = new() { Load = 5 };
        using UnitConditionDefinition silenced = new() { Seconds = 2.5f };
        using AffectUnitsDefinition effect = new() { Conditions = [silenced] };
        using AbilityDefinition ability = new() { Description = "{Effect.Conditions.0.Seconds} s, {Nothing.Here}", Effect = effect };
        using OathsDefinition oaths = new() { BrokenDamageFactor = 0.8f };
        using RhythmDefinition rhythm = new() { StepBonus = 0.2f };
        using DrumBeatDefinition drum = new() { AttackFactor = 1.4f };

        AssertThat(ability.Describe()).IsEqual("2.5 s, {Nothing.Here}");
        AssertThat(DataText.Fill("{BrokenDamageFactor:%} less", oaths)).IsEqual("20% less");
        AssertThat(DataText.Fill("{StepBonus:share} stronger", rhythm)).IsEqual("20% stronger");
        AssertThat(DataText.Fill("{AttackFactor:%} faster", drum)).IsEqual("40% faster");

        // What a card promises is what the match pays, rounded alike.
        AssertThat(DataText.Fill("{Load:prize} of {Load}", beasts, prizePerMille: 500)).IsEqual("3 of 5");
    }
}
