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
        return shipped.With(modes: [.. shipped.Modes.Select(mode => mode.Id == _colony ? mode with { Buildings = [_coalStation, _waterStation, _toolmaker, _gasRig] } : mode)]);
    }

    [Fact]
    public void EveryFactionMayPlaceTheModesBuildingsThatHaveADepositOnTheMap()
    {
        MatchDefinitions withCoal = Catalogue().ReachableBy(_both, [.. _raw, _coal], _colony);

        Assert.All(withCoal.Factions, faction => Assert.True(faction.CanPlace(_coalStation) && faction.CanPlace(_toolmaker)));
        Assert.All(withCoal.Factions, faction => Assert.False(faction.CanPlace(_waterStation) || faction.CanPlace(_gasRig)));
        Assert.NotEmpty(withCoal.RecipesOf(_toolmaker));
        Assert.All(Catalogue().ReachableBy(_both, [.. _raw, _coal]).Factions, faction => Assert.False(faction.CanPlace(_coalStation) || faction.CanPlace(_toolmaker)));
    }

    [Fact]
    public void AModeCannotOfferABuildingThatDoesNotExist() =>
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [TestMatches.ShortCombat with { Buildings = [new DefinitionId("nothing")] }]));
}
