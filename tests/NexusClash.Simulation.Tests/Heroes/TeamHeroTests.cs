using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What a Hero does for its ally in a 2v2: Passive abilities and those cast on a building reach the ally, Many Hats and those that change Units don't.</summary>
public sealed class TeamHeroTests
{
    private static readonly SideId _ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);

    [Fact]
    public void ManyHandsBuildsAndRepairsAnAlliesBuildings()
    {
        (Match match, UnitState hero) = With(ShippedElarans.Id, ShippedHeroes.Maren);
        match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, 1f));
        EntityId site = match.AddBuilding(_ally, ShippedElarans.House, new Vector3(8f, 0f, 0f), underConstruction: true);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 15f));
    }

    [Fact]
    public void ShieldWallLeavesAnAlliesGuardsAlone()
    {
        (Match match, UnitState hero) = With(ShippedElarans.Id, ShippedHeroes.Maren);
        EntityId own = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(2f, 0f, 0f));
        EntityId allied = match.SpawnUnit(_ally, ShippedElarans.Guard, new Vector3(-2f, 0f, 0f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.True(match.GetUnit(own).Conditions.IsBlocking);
        Assert.False(match.GetUnit(allied).Conditions.IsBlocking);
    }

    [Fact]
    public void HoldTheDoorStopsArrivalsAtAnAlliesHq()
    {
        (Match match, UnitState hero) = With(TestHeroes.Clankers, ShippedHeroes.Bulwark);
        EntityId hq = match.AddBuilding(_ally, ShippedElarans.Hq, new Vector3(6f, 0f, 0f));
        TestHeroes.RunSeconds(match, 1f);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: hq);
        float braced = match.GetBuilding(hq).Arrivals!.Elapsed;
        TestHeroes.RunSeconds(match, 4f);

        Assert.Equal(braced, match.GetBuilding(hq).Arrivals!.Elapsed, 2);
        TestHeroes.RunSeconds(match, 4f);
        Assert.True(match.GetBuilding(hq).Arrivals!.Elapsed > braced + 1f);
    }

    [Fact]
    public void ManyHatsLeavesAnAlliesRetrainingAlone()
    {
        (Match match, UnitState hero) = With(ShippedElarans.Id, ShippedHeroes.Maren);
        EntityId barracks = match.AddBuilding(_ally, ShippedElarans.Barracks, new Vector3(0f, 0f, 14f));
        TestMatches.SetGoods(match, _ally, ShippedGoods.Of(wood: 100, metal: 100));

        Assert.True(hero.IsAlive);
        float usual = ShippedDefinitions.Retrain(ShippedElarans.Barracks, ShippedElarans.Worker, ShippedElarans.Guard).Seconds;
        Assert.InRange(TestHeroes.TrainingSeconds(match, barracks), usual - 0.1f, usual + 0.2f);
    }

    private static (Match Match, UnitState Hero) With(DefinitionId faction, DefinitionId hero)
    {
        MatchStartSettings settings = new(MatchFormat.TwoVsTwo, 7)
        {
            FogOfWar = false,
            MapSize = new Vector2(64f, 64f),
            Factions = [.. MatchFormats.Sides(MatchFormat.TwoVsTwo).Select(side => side == SideId.Cyan ? faction : side == _ally ? ShippedElarans.Id : TestHeroes.Clankers)],
        };
        Match match = new(settings, TestDamage.WithAttackers(ShippedDefinitions.Create()), TestMaps.FlatPathfinder(64, 64));
        Vector3[] corners = [new(-28f, 0f, -28f), new(28f, 0f, 28f), new(-28f, 0f, 28f), new(28f, 0f, -28f)];
        foreach ((SideId side, Vector3 corner) in MatchFormats.Sides(MatchFormat.TwoVsTwo).Zip(corners))
        {
            match.AddBuilding(side, match.FactionOf(side).Hq, corner);
        }

        return (match, match.GetUnit(match.SpawnUnit(SideId.Cyan, hero, Vector3.Zero)));
    }
}
