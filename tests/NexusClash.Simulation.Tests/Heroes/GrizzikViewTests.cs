using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer knows of Boss Grizzik, his Scrap and what he blows up, on the Host and over LAN.</summary>
public sealed class GrizzikViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);

    [Fact]
    public void EveryoneSeesHimOnFootAndOnlyHisSideKnowsWhatHeStillNeeds()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(-6f, 0f, 0f));
        match.AddPile(ShippedGoods.Scrap, new Vector3(-6f, 0f, 0f), 12, 120f);
        TestHeroes.RunSeconds(match, 1f);

        MatchView own = Observer.Observe(match, _cyan);
        MatchView enemy = Observer.Observe(match, _orange);

        Assert.True(own.TryGetUnit(hero, out UnitView mine));
        Assert.Equal((ShippedHeroes.GrizzikOnFoot, ShippedHeroes.Grizzik, ShippedDefinitions.Effect<LeaveBody>(ShippedHeroes.Grizzik).RebuildGoods - 12), (mine.Definition, mine.Detail!.Hero!.Hero, mine.Detail.Hero.GoodsToRebuild));
        Assert.Equal((hero, ShippedHeroes.Grizzik), (own.SideOf(SideId.Cyan)!.Hero!.Unit, own.SideOf(SideId.Cyan)!.Hero!.Definition));
        Assert.True(enemy.TryGetUnit(hero, out UnitView theirs));
        Assert.Equal((ShippedHeroes.GrizzikOnFoot, ShippedDefinitions.Unit(ShippedHeroes.GrizzikOnFoot).MaxHp, null), (theirs.Definition, theirs.MaxHp, theirs.Detail));
        Assert.Null(enemy.SideOf(SideId.Cyan)!.Hero);
    }

    [Fact]
    public void ABlastShowsWhereItIsSeenAndWhoCausedItOnlyToWhoSeesHim()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f);
        MatchView own = Observer.Observe(match, _cyan);
        MatchView enemy = Observer.Observe(match, _orange);
        AbilityBlast seen = new(3, SideId.Cyan, new Vector3(5f, 0f, 0f), hero, Vector3.Zero, 1.5f);
        AbilityBlast fromHiding = seen with { Caster = new EntityId(9999) };

        Assert.Equal(seen, Assert.Single(Observer.FilterEvents([seen], null, enemy)));
        Assert.Equal(fromHiding, Assert.Single(Observer.FilterEvents([fromHiding], null, own)));
        Assert.Equal(fromHiding with { Caster = EntityId.None, From = seen.Position }, Assert.Single(Observer.FilterEvents([fromHiding], null, enemy)));
    }

    [Fact]
    public void InTheFogAnEnemyIsToldNeitherOfHisRocketsNorOfThePilesHeRolls()
    {
        Match match = TestHeroes.Match(ShippedSnaggletooths.Id, fogOfWar: true);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Grizzik, new Vector3(-10f, 0f, 0f));
        match.AddPile(ShippedGoods.Scrap, new Vector3(-4f, 0f, 0f), 5, 120f);
        TestHeroes.RunSeconds(match, 0.2f);
        AbilityBlast blast = new(match.Tick, SideId.Cyan, new Vector3(-14f, 0f, 0f), hero, new Vector3(-10f, 0f, 0f), 1.5f);

        MatchView blind = Observer.Observe(match, _orange);
        Assert.Empty(Observer.FilterEvents([blast], null, blind));
        Assert.Empty(blind.Piles);

        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(-4f, 0f, 6f));
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.Single(Observer.Observe(match, _orange).Piles);
    }

    [Fact]
    public void AKickedBuildingLooksKickedToEveryone()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f);
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 6f);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            Assert.True(Observer.Observe(match, viewer).TryGetBuilding(hovel, out BuildingView kicked));
            Assert.Equal(BuildingConditionFlags.Kicked, kicked.Conditions);
        }
    }

    [Fact]
    public void TheWireCarriesHimOnFootHisBlastsAndKickedBuildings()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hero = SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f);
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 6f);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(-6f, 0f, 0f));
        AbilityBlast blast = new(3, SideId.Cyan, Vector3.One, hero, Vector3.UnitX, 3.5f);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [blast]));
            Assert.Equal(view with { Fog = null }, decoded.View);
            Assert.Equal(blast, Assert.Single(decoded.Events));
        }
    }

    [Theory]
    [InlineData(AbilitySlot.FirstCombat)]
    [InlineData(AbilitySlot.SecondCombat)]
    public void NeitherRocketsNorEjectGoWhereHisSideHasNeverSeen(AbilitySlot slot)
    {
        // He sees further than he reaches, so only one who sees less can be asked to.
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions nearSighted = shipped.With(units: [.. shipped.Units.Select(unit => unit.Id == ShippedHeroes.Grizzik ? unit with { SightRange = 3f } : unit)]);
        Match match = TestHeroes.Match(ShippedSnaggletooths.Id, fogOfWar: true, definitions: nearSighted);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Grizzik, Vector3.Zero);
        TestHeroes.RunSeconds(match, 0.2f);

        Assert.False(TestHeroes.Cast(match, hero, slot, new Vector3(7f, 0f, 0f)).Succeeded);
        Assert.Equal((ShippedHeroes.Grizzik, 0f), (match.GetUnit(hero).Definition, match.GetUnit(hero).Hero!.CooldownOf(slot)));
        Assert.True(TestHeroes.Cast(match, hero, slot, new Vector3(2f, 0f, 0f)).Succeeded);
    }
}
