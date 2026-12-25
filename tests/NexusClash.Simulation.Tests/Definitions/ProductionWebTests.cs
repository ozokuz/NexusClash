using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>The shipped buildings and recipes fit together: on every world, whatever is needed can be made there.</summary>
public sealed class ProductionWebTests
{
    private static readonly DefinitionId _nexusCores = new("nexus_cores");
    private static readonly DefinitionId _parts = new("parts");

    /// <summary>What the "Short Economy" column of docs/ideas/modes/production-chains.md makes.</summary>
    private static readonly DefinitionId[] _chainGoods =
    [
        .. new[]
        {
            "planks", "metal", "tools", "grain", "fibre", "rations", "clothes", "glass", "medicine", "parts", "engines", "instruments", "nexus_cores", "paste",
            "brandy", "fizz", "jewels",
        }.Select(good => new DefinitionId(good)),
    ];

    /// <summary>Both worlds in each Match mode that has the shared buildings.</summary>
    public static TheoryData<string, string> WorldsAndModes()
    {
        TheoryData<string, string> all = [];
        foreach (EnvironmentRecord world in Worlds)
        {
            all.Add(world.Id.ToString(), "short_economy");
            all.Add(world.Id.ToString(), "long_combined");
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WorldsAndModes))]
    public void OnBothWorldsEveryGoodUpToNexusCoresCanBeMade(string world, string mode)
    {
        ProductionWeb web = BuildersOn(world, mode, TestBuilders.Catalogue());

        Assert.Empty(web.Problems());
        Assert.Contains(_nexusCores, web.Goods);
    }

    [Fact]
    public void ARecipeWhoseInputNothingMakesIsAProblem()
    {
        MatchDefinitions all = TestBuilders.Catalogue();

        string[] problems = BuildersOn("test_forest", "long_combined", all.With(recipes: [.. all.Recipes.Where(recipe => recipe.MainGood != _parts)])).Problems();

        Assert.Contains("engine_works needs parts", problems);
    }

    [Fact]
    public void EveryShippedFactionCanMakeWhatItsRecipesNeed()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        List<string> problems = [];
        foreach (EnvironmentRecord world in shipped.Environments)
        {
            foreach (MatchModeRecord mode in shipped.Modes)
            {
                foreach (FactionRecord faction in shipped.Factions)
                {
                    DefinitionId[] raw = [.. TestBuilders.RawResourcesOf(world)];
                    MatchDefinitions played = shipped.PlayedIn(shipped.ModeOrDefault(mode.Id)).ReachableBy([faction.Id], raw, mode.Id);
                    problems.AddRange(new ProductionWeb(played, played.Factions[0], [.. raw, .. BoughtRaw(played, mode)]).Problems().Select(problem => $"{faction.Id} on {world.Id} in {mode.Id}: {problem}"));
                }
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>With the Raw resources given, whoever plays Short Economy can make every Good of its chains, and all that the buildings it may place are for.</summary>
    [Fact]
    public void EveryShippedFactionCanMakeEachGoodOfShortEconomyFromRawResources()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.ModeOrDefault(new DefinitionId("short_economy"));
        foreach (EnvironmentRecord world in shipped.Environments)
        {
            foreach (FactionRecord faction in shipped.Factions)
            {
                DefinitionId[] raw = [.. TestBuilders.RawResourcesOf(world)];
                MatchDefinitions played = shipped.PlayedIn(mode).ReachableBy([faction.Id], raw, mode.Id);
                ProductionWeb web = new(played, played.Factions[0], [.. raw, .. BoughtRaw(played, mode)]);

                Assert.Empty(_chainGoods.Except(web.Goods));
                Assert.Empty(played.Recipes.Where(recipe => played.Factions[0].CanPlace(recipe.Factory)).SelectMany(recipe => recipe.Outputs).Select(output => output.Good).Except(web.Goods));
            }
        }
    }

    /// <summary>The Raw resources that a Map may lack but the Exchange of <paramref name="mode"/> sells.</summary>
    private static IEnumerable<DefinitionId> BoughtRaw(MatchDefinitions played, MatchModeRecord mode) =>
        mode.Economy == null ? [] : played.Goods.Where(good => good.IsOnMarket && good.DepositYield > 0).Select(good => good.Id);

    private static EnvironmentRecord[] Worlds => [TestBuilders.Forest, TestBuilders.MineralPlanet];

    private static ProductionWeb BuildersOn(string worldId, string mode, MatchDefinitions all)
    {
        DefinitionId[] raw = [.. TestBuilders.RawResourcesOf(Worlds.Single(world => world.Id == new DefinitionId(worldId)))];
        MatchDefinitions played = all.ReachableBy([TestBuilders.Builders], raw, new DefinitionId(mode));
        return new ProductionWeb(played, played.Factions[0], raw);
    }
}
