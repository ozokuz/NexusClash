using System.Linq;
using GdUnit4;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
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
    public void ATextShowsTheNumbersOfItsDataAsPlainOnesAndAsPercentages()
    {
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
    }
}
