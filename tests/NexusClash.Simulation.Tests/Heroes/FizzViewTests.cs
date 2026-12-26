using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer knows of Auntie Fizz's bombs, barrels and the sites she strips, on the Host and over LAN.</summary>
public sealed class FizzViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);

    private static float BombSeconds => ShippedDefinitions.Effect<StickyBomb>(ShippedHeroes.Fizz).Seconds;

    [Fact]
    public void ABombShowsOnItsUnitToEveryoneWhoSeesThat()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f);
        EntityId target = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 6f, 0f, SideId.Orange);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        Assert.True(TestOrders.Move(match, [target], new Vector3(12f, 0f, 0f)).Succeeded);
        TestHeroes.RunSeconds(match, 1f);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            AbilityAreaView bomb = Assert.Single(Observer.Observe(match, viewer).Areas);
            Assert.Equal((target, match.GetUnit(target).Position), (bomb.Carrier, bomb.Position));
            Assert.InRange(bomb.SecondsLeft, BombSeconds - 1.2f, BombSeconds - 1f);
        }
    }

    [Fact]
    public void HerSideIsNotToldWhereABombGoesInTheFog()
    {
        Match match = TestHeroes.Match(ShippedSnaggletooths.Id, ShippedSnaggletooths.Id, fogOfWar: true);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Fizz, Vector3.Zero);
        EntityId target = match.SpawnUnit(SideId.Orange, ShippedSnaggletooths.Worker, new Vector3(7f, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        Assert.Single(Observer.Observe(match, _cyan).Areas);
        TestHeroes.Kill(match, hero);
        TestHeroes.RunSeconds(match, 1f);

        Assert.Empty(Observer.Observe(match, _cyan).Areas);
        Assert.Equal(target, Assert.Single(Observer.Observe(match, _orange).Areas).Carrier);

        AbilityBlast blast = Assert.Single(SnaggletoothStage.Events(match, BombSeconds - 1f).OfType<AbilityBlast>());
        Assert.Empty(Observer.FilterEvents([blast], null, match, _cyan));
        Assert.Equal(blast with { Caster = EntityId.None }, Assert.Single(Observer.FilterEvents([blast], null, match, _orange)));
    }

    [Fact]
    public void ABombInsideABuildingShowsOnlyToTheSideOfItsUnit()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f);
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 10f, 0f, SideId.Orange);
        EntityId target = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 7.2f, 0f, SideId.Orange);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [target], workshop).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 2f));

        Assert.Empty(Observer.Observe(match, _cyan).Areas);
        Assert.Single(Observer.Observe(match, _orange).Areas);
        Assert.Single(Observer.Observe(match, Viewer.Spectator).Areas);
    }

    [Fact]
    public void ABarrelShowsToWhoSeesItAndToHerTeamWhereverItRolls()
    {
        Match match = TestHeroes.Match(ShippedSnaggletooths.Id, ShippedSnaggletooths.Id, fogOfWar: true);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Fizz, new Vector3(-10f, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 0f));

        Assert.Single(Observer.Observe(match, _cyan).Areas);
        Assert.Empty(Observer.Observe(match, _orange).Areas);
        match.SpawnUnit(SideId.Orange, ShippedSnaggletooths.Worker, new Vector3(-4f, 0f, 5f));
        TestHeroes.RunSeconds(match, 0.5f);
        Assert.Equal(EntityId.None, Assert.Single(Observer.Observe(match, _orange).Areas).Carrier);
    }

    [Fact]
    public void AStrippedSiteLooksStrippedToEveryoneAndOnlyHerSideKnowsWhatSheDoes()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        (EntityId hero, EntityId site) = Stripping(match);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            Assert.True(Observer.Observe(match, viewer).TryGetBuilding(site, out BuildingView stripped));
            Assert.Equal(BuildingConditionFlags.Stripped, stripped.Conditions);
        }

        Assert.True(Observer.Observe(match, _cyan).TryGetUnit(hero, out UnitView own));
        Assert.Equal(new UnitActivity(UnitActivityKind.Stripping, ShippedSnaggletooths.Hovel), own.Detail!.Activity);
        Assert.True(Observer.Observe(match, _orange).TryGetUnit(hero, out UnitView enemy));
        Assert.Null(enemy.Detail);
    }

    [Fact]
    public void TheWireCarriesHerBombsBarrelsAndStrippedSites()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        (EntityId hero, _) = Stripping(match);
        EntityId target = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, -6f, 0f, SideId.Orange);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 9f));
        AbilityBlast blast = new(3, SideId.Cyan, Vector3.One, hero, Vector3.UnitX, 2f, IsKnownToTeam: false);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            Assert.Equal([target, EntityId.None], view.Areas.Select(area => area.Carrier));
            var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [blast]));
            Assert.Equal(view with { Fog = null }, decoded.View);
            Assert.Equal(blast, Assert.Single(decoded.Events));
        }
    }

    private static (EntityId Hero, EntityId Site) Stripping(Match match)
    {
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f);
        EntityId site = match.AddBuilding(SideId.Orange, ShippedSnaggletooths.Hovel, new Vector3(4f, 0f, 0f), underConstruction: true);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: site);
        TestHeroes.RunSeconds(match, 0.5f);
        return (hero, site);
    }
}
