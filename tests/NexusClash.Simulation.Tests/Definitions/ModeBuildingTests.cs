using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>A Match mode offers buildings of its own to every Faction, besides those each has.</summary>
public sealed class ModeBuildingTests
{
    private static readonly DefinitionId _colony = new("long_combined");
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DefinitionId _coalStation = new("coal_station");
    private static readonly DefinitionId _waterStation = new("water_station");
    private static readonly DefinitionId _toolmaker = new("toolmaker");
    private static readonly DefinitionId _gasRig = new("gas_rig");
    private static readonly DefinitionId[] _raw = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
    private static readonly DefinitionId[] _both = [TestFactions.Clankers, ShippedElarans.Id];

    private static MatchDefinitions Catalogue()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        return shipped.With(modes: [.. shipped.Modes.Select(mode => mode.Id == _colony ? mode with { Buildings = [_coalStation, _waterStation, new("sawmill"), _toolmaker, _gasRig] } : mode)]);
    }

    [Fact]
    public void EveryFactionMayPlaceTheModesBuildingsThatHaveADepositOnTheMap()
    {
        MatchDefinitions withCoal = Catalogue().ReachableBy(_both, [.. _raw, _coal, new("stone")], _colony);

        Assert.All(withCoal.Factions, faction => Assert.True(faction.CanPlace(_coalStation) && faction.CanPlace(_toolmaker)));
        Assert.All(withCoal.Factions, faction => Assert.False(faction.CanPlace(_waterStation) || faction.CanPlace(_gasRig)));
        Assert.NotEmpty(withCoal.RecipesOf(_toolmaker));
        Assert.All(Catalogue().ReachableBy(_both, [.. _raw, _coal]).Factions, faction => Assert.False(faction.CanPlace(_coalStation) || faction.CanPlace(_toolmaker)));
    }

    /// <summary>The Clankers make no Mana, but others do on this Map, so they can buy it. Salt, Gas and Petrified Wood nobody has here.</summary>
    [Fact]
    public void AFactoryIsOfferedAndAGoodListedOnlyWhereItsInputsCanBeHad()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord forest = shipped.EnvironmentOrDefault(new("forest_world"));
        MatchDefinitions played = shipped.ReachableBy([TestFactions.Clankers], forest.PlayedIn(_colony).RawResources.Select(raw => raw.Good), _colony, forest);
        FactionRecord clankers = played.Factions.Single();

        Assert.True(clankers.CanPlace(new("core_foundry")));
        Assert.True(clankers.CanPlace(new("brickworks")));
        Assert.All(["stone_saw", "ice_melter", "paste_vats", "fizz_works"], id => Assert.False(clankers.CanPlace(new(id)), id));
        Assert.Empty(played.Goods.Select(good => good.Id.Value).Intersect(["salt", "gas", "petrified_wood", "paste", "fizz"]));
        Assert.Equal(["apothecary", "apothecary_brandy"], played.RecipesOf(new("apothecary")).Select(recipe => recipe.Id.Value));
    }

    [Fact]
    public void AModeCannotOfferABuildingThatDoesNotExist() =>
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [TestMatches.ShortCombat with { Buildings = [new DefinitionId("nothing")] }]));
}
