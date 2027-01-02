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
    private static readonly DefinitionId _glass = new("glass");

    [Fact]
    public void ARecipeWhoseInputNothingMakesIsAProblem()
    {
        MatchDefinitions without = _shipped.With(recipes: [.. _shipped.Recipes.Where(recipe => recipe.MainGood != _glass)]);

        Assert.Contains("instrument_maker needs glass", ProblemsIn(without));
        Assert.DoesNotContain("instrument_maker needs glass", ProblemsIn(_shipped));

        static string[] ProblemsIn(MatchDefinitions all) =>
            WebOf(all, all.GetFaction(ShippedElarans.Id), all.Environments[0], all.Modes.Single(mode => mode.Id.Value == "long_combined")).Problems();
    }

    /// <summary>
    /// In a Match mode with shared buildings, some need a Good that not every Faction makes: only the Elarans make Mana, and the
    /// Snaggletooths make Scrap where others make Metal. The Gorrakai don't gather Crystal. Those are named here as bought. Nothing else may be missing.
    /// </summary>
    [Fact]
    public void EveryShippedFactionCanMakeWhatItsRecipesNeed() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) => WebOf(_shipped, faction, world, mode).Problems()));

    /// <summary>What a match offers is worked out apart from this web, from what every Faction can make, so the two check each other.</summary>
    [Fact]
    public void AMatchHoldsExactlyTheRecipesThatCanRunOnItsWorld()
    {
        string[] wrong = ForEveryMatch((faction, world, mode) =>
        {
            DefinitionId[] offered = [.. _shipped.ReachableBy([faction.Id], RawOf(world, mode), mode.Id, world).Recipes.Select(recipe => recipe.Id)];
            ProductionWeb web = WebOf(_shipped, faction, world, mode);
            IEnumerable<DefinitionId> inGlades = (mode.Glades?.Catalogue ?? []).Where(glade => glade.Environments.Count == 0 || glade.Environments.Contains(world.Id)).SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Buildings);
            IEnumerable<DefinitionId> inStories = (mode.Events?.Stories ?? []).SelectMany(story => story.Buildings);
            DefinitionId[] runnable = [.. web.Runnable.Union(web.RunnableIn(inGlades.Concat(inStories)))];
            return offered.Except(runnable).Select(id => $"{id} can't run").Concat(runnable.Except(offered).Select(id => $"{id} is missing"));
        });
        Assert.True(wrong.Length == 0, string.Join('\n', wrong));
    }

    [Fact]
    public void EveryShippedFactionCanPayForAFighterOnEveryWorld() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) => mode.IsCombatOff || WebOf(_shipped, faction, world, mode).CanPayForAFighter() ? [] : ["no fighter"]));

    /// <summary>
    /// Every line of every Bill can be paid, on every world, with something that the Tiers before it open. What a Side starts with pays for its
    /// first buildings, where the world has no Wood, but no Bill.
    /// </summary>
    [Fact]
    public void EveryShippedFactionCanPayForEachTierWithWhatTheOnesBeforeItOpen()
    {
        string[] unpaid = ForEveryMatch((faction, world, mode) =>
        {
            BuildRights rights = _shipped.RightsOf(faction.Id, mode.Id);
            return Enumerable.Range(1, Math.Max(0, rights.Tiers.Count - 1)).SelectMany(tier =>
            {
                IEnumerable<DefinitionId> opening = [.. mode.OpeningGoods.Select(amount => amount.Good), .. faction.OpeningGoods.Select(amount => amount.Good)];
                MatchDefinitions played = In(world, mode, _shipped);
                ProductionWeb web = new(played, played.GetFaction(faction.Id), mode, RawOf(world, mode), opening, id => rights.Of(id, new SideProgress(tier - 1)).IsAllowed);
                return rights.Tiers[tier].Bill.Where(line => !line.Choices.Any(choice => web.Made.Contains(choice.Good)))
                    .Select(line => $"nothing pays {string.Join(" or ", line.Choices.Select(choice => choice.Good))} for {rights.Tiers[tier].Id}");
            });
        });

        Assert.True(unpaid.Length == 0, string.Join('\n', unpaid));
    }

    /// <summary>Where fighters eat out of their Packs, some kitchen for what their Faction eats must stand on every world.</summary>
    [Fact]
    public void EveryShippedFactionCanCookForItsFightersOnEveryWorld() =>
        Assert.Empty(ForEveryMatch((faction, world, mode) => mode.Supply == null || faction.Food is not UpkeepRecord food
            || WebWithoutMarket(faction, world, mode, [.. BoughtBy(faction.Id.Value).Select(good => new DefinitionId(good))]).Goods.Any(good => good == food.Good || good == food.OtherGood) ? [] : ["nothing to eat"]));

    private static string[] ForEveryMatch(Func<FactionRecord, EnvironmentRecord, MatchModeRecord, IEnumerable<string>> problems) =>
    [
        .. from world in _shipped.Environments
           from mode in _shipped.Modes
           from faction in _shipped.Factions
           from problem in problems(faction, world, mode)
           select $"{faction.Id} on {world.Id} in {mode.Id}: {problem}",
    ];

    /// <summary>
    /// What a Side in Short Economy can only get from others: Raw resources the world lacks, what is made only of those, and the own Goods of
    /// other Factions. The Gorrakai gather no Crystal anywhere, so they buy it too, and can then make everything else.
    /// </summary>
    [Theory]
    [InlineData("forest_world", "salt sulphur gas ice petrified_wood paste fizz")]
    [InlineData("mineral_planet", "coal berries brandy")]
    [InlineData("breaker_fields", "berries brandy coal ice ore petrified_wood sulphur")]
    [InlineData("restless_dunes", "berries brandy coal gas ice fizz")]
    [InlineData("drowned_moor", "berries brandy gas ice petrified_wood sulphur fizz")]
    [InlineData("hollow_below", "berries brandy clothes fizz gas herbs ice medicine paste petrified_wood sulphur")]
    [InlineData("broken_sky", "salt sulphur gas ice petrified_wood paste fizz")]
    [InlineData("long_frost", "berries brandy salt sulphur gas petrified_wood paste fizz")]
    public void EveryShippedFactionCanMakeAllOfShortEconomyButWhatTheWorldLacks(string world, string bought)
    {
        string[] own = ["scrap", "shinies", "honey"];
        Assert.All(_shipped.Factions, faction =>
        {
            ProductionWeb web = WebWithoutMarket(
                faction, _shipped.EnvironmentOrDefault(new(world)), _shipped.ModeOrDefault(new("short_economy")), faction.Id.Value == "gorrakai" ? [ShippedGoods.Crystal] : []);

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

    /// <summary>Where the <paramref name="mode"/> has a Market, everything it trades is bought; elsewhere only what the Faction is named for above.</summary>
    private static ProductionWeb WebOf(MatchDefinitions all, FactionRecord faction, EnvironmentRecord world, MatchModeRecord mode)
    {
        MatchDefinitions played = In(world, mode, all);
        IEnumerable<DefinitionId> bought = mode.Economy != null ? played.Goods.Where(good => good.IsOnMarket).Select(good => good.Id)
            : mode.Buildings.Count > 0 ? BoughtBy(faction.Id.Value).Select(good => new DefinitionId(good))
            : [];
        return new ProductionWeb(played, played.GetFaction(faction.Id), mode, RawOf(world, mode), bought);
    }

    /// <summary>What the Faction can make in a match in <paramref name="mode"/> from what it gathers itself and <paramref name="bought"/>, though it could buy more.</summary>
    private static ProductionWeb WebWithoutMarket(FactionRecord faction, EnvironmentRecord world, MatchModeRecord mode, params DefinitionId[] bought)
    {
        MatchDefinitions played = _shipped.ReachableBy([faction.Id], RawOf(world, mode), mode.Id, world).WithCostsIn(world.PlayedIn(mode.Id));
        FactionRecord offered = played.GetFaction(faction.Id);
        IEnumerable<DefinitionId> gathered = RawOf(world, mode).Where(good =>
            played.Recipes.Any(recipe => recipe.OnDeposit == good && recipe.Outputs.All(made => made.Good != good) && played.GetBuilding(recipe.Factory).KnowHow?.Pit == null)
            || (offered.Buildings.Any(building => played.GetBuilding(building).StationGood == good) && played.Units.Any(unit => unit.Gathering?.Gathers(good) == true)));
        return new ProductionWeb(played, offered, played.ModeOrDefault(mode.Id), gathered, bought);
    }

    /// <summary>What lies there: in Deposits, and in what fills the Map.</summary>
    private static IEnumerable<DefinitionId> RawOf(EnvironmentRecord world, MatchModeRecord mode) =>
        world.PlayedIn(mode.Id).RawResources.Select(resource => resource.Good).Union(world.PlayedIn(mode.Id).Fills.Where(fill => fill.CoversMap && fill.Medium.Amount > 0).Select(fill => fill.Good));

    /// <summary>The catalogue with the recipes, prices and costs <paramref name="world"/> has of its own.</summary>
    private static MatchDefinitions In(EnvironmentRecord world, MatchModeRecord mode, MatchDefinitions all) =>
        all.PlayedIn(mode).WithRecipesOf(world.PlayedIn(mode.Id)).WithPricesOf(world.PlayedIn(mode.Id)).WithCostsIn(world.PlayedIn(mode.Id));
}
