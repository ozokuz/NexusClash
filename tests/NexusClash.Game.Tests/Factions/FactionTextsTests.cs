using System.Linq;
using GdUnit4;
using NexusClash.Data;
using NexusClash.Factions;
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
}
