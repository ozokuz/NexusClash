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
                    MatchDefinitions played = shipped.ReachableBy([faction.Id], raw, mode.Id);
                    problems.AddRange(new ProductionWeb(played, played.Factions[0], raw).Problems().Select(problem => $"{faction.Id} on {world.Id} in {mode.Id}: {problem}"));
                }
            }
        }

        Assert.Empty(problems);
    }

    private static EnvironmentRecord[] Worlds => [TestBuilders.Forest, TestBuilders.MineralPlanet];

    private static ProductionWeb BuildersOn(string worldId, string mode, MatchDefinitions all)
    {
        DefinitionId[] raw = [.. TestBuilders.RawResourcesOf(Worlds.Single(world => world.Id == new DefinitionId(worldId)))];
        MatchDefinitions played = all.ReachableBy([TestBuilders.Builders], raw, new DefinitionId(mode));
        return new ProductionWeb(played, played.Factions[0], raw);
    }
}
