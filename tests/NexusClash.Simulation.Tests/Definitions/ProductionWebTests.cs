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

    /// <summary>
    /// The Elarans can make everything but Ammo, and what each world lacks: on the Forest World whatever starts from Salt, Sulphur, Gas,
    /// Ice or Petrified Wood, and on the Mineral Planet what starts from Coal, Clay or Berries. Those only come from Traders. Meat comes from pens, or
    /// from wildlife, and Short Economy has neither, nor the Goods whose steps it skips.
    /// </summary>
    [Theory]
    [InlineData("forest_world", "short_economy", "salt sulphur gas ice petrified_wood paste fizz clay water meat bricks cloth steel bread slag sawdust manure")]
    [InlineData("forest_world", "long_combined", "salt sulphur gas ice petrified_wood paste fizz")]
    [InlineData("mineral_planet", "short_economy", "coal clay berries brandy water meat bricks cloth steel bread slag sawdust manure")]
    [InlineData("mineral_planet", "long_combined", "coal clay berries brandy")]
    public void EveryGoodThatAWorldIsMeantToGiveCanBeMadeThere(string world, string mode, string exceptions)
    {
        ProductionWeb web = WebOf(_shipped, "elarans", world, mode);

        Assert.Empty(web.Problems());
        Assert.Equal(
            exceptions.Split(' ').Order(),
            ShippedData.Rules.Goods.Select(good => good.Id).Except(web.Goods).Select(good => good.Value).Order());
    }

    [Fact]
    public void ARecipeWhoseInputNothingMakesIsAProblem()
    {
        MatchDefinitions without = _shipped.With(recipes: [.. _shipped.Recipes.Where(recipe => recipe.MainGood != _parts)]);

        Assert.Contains("engine_works needs parts", WebOf(without, "elarans", "forest_world", "long_combined").Problems());
    }

    /// <summary>
    /// In a Match mode with shared buildings, some need a Good that not every Faction makes: only the Elarans make Mana, and the
    /// Snaggletooths make Scrap where others make Metal. The Gorrakai don't gather Crystal. Those are named here as bought. Nothing else may be missing.
    /// </summary>
    [Fact]
    public void EveryShippedFactionCanMakeWhatItsRecipesNeed()
    {
        string[] problems =
        [
            .. from world in _shipped.Environments
               from mode in _shipped.Modes
               from faction in _shipped.Factions
               from problem in WebOf(_shipped, faction.Id.Value, world.Id.Value, mode.Id.Value, mode.Buildings.Count > 0 ? BoughtBy(faction.Id.Value) : []).Problems()
               select $"{faction.Id} on {world.Id} in {mode.Id}: {problem}",
        ];

        Assert.Empty(problems);
    }

    /// <summary>
    /// What a Side in Short Economy can only get from others: Raw resources the world lacks, what is made only of those, and the own Goods of
    /// other Factions. The Gorrakai gather no Crystal anywhere, so they buy it too, and can then make everything else.
    /// </summary>
    [Theory]
    [InlineData("forest_world", "salt sulphur gas ice petrified_wood paste fizz")]
    [InlineData("mineral_planet", "coal berries brandy")]
    public void EveryShippedFactionCanMakeAllOfShortEconomyButWhatTheWorldLacks(string world, string bought)
    {
        string[] own = ["scrap", "shinies", "honey"];
        Assert.All(_shipped.Factions, faction =>
        {
            string id = faction.Id.Value;
            ProductionWeb web = WebOf(_shipped, id, world, "short_economy", id == "gorrakai" ? ["crystal"] : []);

            Assert.Equal(
                bought.Split(' ').Order(),
                _shipped.Goods.Where(good => good.IsOnMarket).Select(good => good.Id).Except(web.Goods).Select(good => good.Value).Except(own).Order());
        });
    }

    private static string[] BoughtBy(string faction) => faction switch
    {
        "elarans" => [],
        "snaggletooths" => ["mana", "metal"],
        "gorrakai" => ["mana", "crystal"],
        _ => ["mana"],
    };

    private static ProductionWeb WebOf(MatchDefinitions all, string factionId, string world, string mode, params string[] bought)
    {
        DefinitionId id = new(factionId);
        DefinitionId[] raw = [.. all.EnvironmentOrDefault(new DefinitionId(world)).PlayedIn(new DefinitionId(mode)).RawResources.Select(resource => resource.Good)];
        MatchDefinitions played = all.ReachableBy([id], raw, new DefinitionId(mode));
        FactionRecord faction = played.Factions[0];
        IEnumerable<DefinitionId> gathered = raw.Where(good =>
            faction.Buildings.Any(building => played.GetBuilding(building).StationGood == good) && played.Units.Any(unit => unit.Gathering?.Gathers(good) == true));
        return new ProductionWeb(played, faction, [.. gathered, .. bought.Select(good => new DefinitionId(good))]);
    }
}
