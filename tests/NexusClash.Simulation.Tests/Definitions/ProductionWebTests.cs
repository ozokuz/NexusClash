using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>The shipped worlds, buildings and recipes fit together: on every world, whatever is needed can be made there.</summary>
public sealed class ProductionWebTests
{
    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();
    private static readonly DefinitionId _parts = new("parts");

    [Fact]
    public void ARecipeWhoseInputNothingMakesIsAProblem()
    {
        MatchDefinitions without = _shipped.With(recipes: [.. _shipped.Recipes.Where(recipe => recipe.MainGood != _parts)]);

        Assert.Contains("engine_works needs parts", ProblemsIn(without));
        Assert.DoesNotContain("engine_works needs parts", ProblemsIn(_shipped));

        static string[] ProblemsIn(MatchDefinitions all) =>
            WebOf(all, all.GetFaction(ShippedElarans.Id), all.Environments[0], all.Modes.Single(mode => mode.Id.Value == "long_combined")).Problems();
    }

    /// <summary>
    /// In a Match mode with shared buildings, some need a Good that not every Faction makes: only the Elarans make Mana, and the
    /// Snaggletooths make Scrap where others make Metal. Those two are named here as bought. Nothing else may be missing.
    /// </summary>
    [Fact]
    public void EveryShippedFactionCanMakeWhatItsRecipesNeed() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) => WebOf(_shipped, faction, world, mode).Problems()));

    /// <summary>What a match offers is worked out apart from this web, from what every Faction can make, so the two check each other.</summary>
    [Fact]
    public void AMatchHoldsExactlyTheRecipesThatCanRunOnItsWorld() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) =>
        {
            DefinitionId[] offered = [.. _shipped.ReachableBy([faction.Id], RawOf(world, mode), mode.Id).Recipes.Select(recipe => recipe.Id)];
            DefinitionId[] runnable = [.. WebOf(_shipped, faction, world, mode).Runnable];
            return offered.Except(runnable).Select(id => $"{id} can't run").Concat(runnable.Except(offered).Select(id => $"{id} is missing"));
        }));

    [Fact]
    public void EveryShippedFactionCanPayForAFighterOnEveryWorld() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) => WebOf(_shipped, faction, world, mode).CanPayForAFighter() ? [] : ["no fighter"]));

    private static string[] ForEveryMatch(Func<FactionRecord, EnvironmentRecord, MatchModeRecord, IEnumerable<string>> problems) =>
    [
        .. from world in _shipped.Environments
           from mode in _shipped.Modes
           from faction in _shipped.Factions
           from problem in problems(faction, world, mode)
           select $"{faction.Id} on {world.Id} in {mode.Id}: {problem}",
    ];

    private static string[] BoughtBy(string faction) => faction switch
    {
        "elarans" => [],
        "snaggletooths" => ["mana", "metal"],
        _ => ["mana"],
    };

    private static ProductionWeb WebOf(MatchDefinitions all, FactionRecord faction, EnvironmentRecord world, MatchModeRecord mode) =>
        new(all, faction, mode, RawOf(world, mode), mode.Buildings.Count > 0 ? BoughtBy(faction.Id.Value).Select(good => new DefinitionId(good)) : []);

    private static IEnumerable<DefinitionId> RawOf(EnvironmentRecord world, MatchModeRecord mode) => world.PlayedIn(mode.Id).RawResources.Select(resource => resource.Good);
}
