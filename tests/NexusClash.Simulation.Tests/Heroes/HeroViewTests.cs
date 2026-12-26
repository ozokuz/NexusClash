using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer knows of Heroes, on the Host, over LAN and in a Replay.</summary>
public sealed class HeroViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);

    [Fact]
    public void ASideKnowsItsHeroAndItsReviveCostAndTheEnemyDoesNot()
    {
        (Match match, EntityId home, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);

        SideHeroView alive = Observer.Observe(match, _cyan).SideOf(SideId.Cyan)!.Hero!;
        Assert.Equal(new SideHeroView(hero.Id, ShippedHeroes.Foreman, EntityId.None, 0f), alive);
        Assert.Null(Observer.Observe(match, _orange).SideOf(SideId.Cyan)!.Hero);

        TestHeroes.Kill(match, hero.Id);
        float half = match.Definitions.Rules.HeroRespawnSeconds / 2f;
        TestHeroes.RunSeconds(match, half);

        MatchView view = Observer.Observe(match, _cyan);
        Assert.False(view.SideOf(SideId.Cyan)!.Hero!.IsAlive);
        Assert.True(view.TryGetBuilding(home, out BuildingView building));
        HeroHomeView homeView = building.Detail!.HeroHome!;
        Assert.False(homeView.IsHeroAlive);
        Assert.Equal(half, homeView.RespawnSeconds, 0.2f);
        Assert.Equal(match.ReviveCostOf(SideId.Cyan, ShippedHeroes.SwitchRoom), homeView.ReviveCost);
    }

    [Fact]
    public void AHeroInsideItsBuildingSaysWhere()
    {
        (Match match, EntityId home, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);
        TestDamage.Deal(match, hero.Id, 200);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [hero.Id], home)).Succeeded);
        TestHeroes.RunSeconds(match, 4f);

        MatchView view = Observer.Observe(match, _cyan);

        Assert.Equal(home, view.SideOf(SideId.Cyan)!.Hero!.Inside);
        Assert.True(view.TryGetBuilding(home, out BuildingView building));
        Assert.Equal(hero.Id, Assert.Single(building.Detail!.Interior!.Units).Id);
    }

    [Fact]
    public void CooldownsAreTheTeamsAndConditionsAreEveryones()
    {
        (Match match, _, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);
        EntityId robot = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, hero.Position + new Vector3(2f, 0f, 0f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        MatchView own = Observer.Observe(match, _cyan);
        MatchView enemy = Observer.Observe(match, _orange);

        float cooldown = ShippedDefinitions.Ability(ShippedHeroes.Foreman, AbilitySlot.FirstCombat).CooldownSeconds;
        Assert.True(own.TryGetUnit(hero.Id, out UnitView mine));
        Assert.InRange(mine.Detail!.Hero!.CooldownOf(AbilitySlot.FirstCombat), cooldown - 1f, cooldown);
        Assert.Equal(0f, mine.Detail.Hero.CooldownOf(AbilitySlot.SecondCombat));
        Assert.True(enemy.TryGetUnit(hero.Id, out UnitView theirs));
        Assert.Null(theirs.Detail);
        Assert.True(enemy.TryGetUnit(robot, out UnitView overclocked));
        Assert.Equal(UnitConditionFlags.MovesFaster | UnitConditionFlags.AttacksFaster, overclocked.Conditions);
    }

    [Fact]
    public void AnEnemySeesOnlyThePortalMouthInItsSight()
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, fogOfWar: true);
        match.AddBuilding(SideId.Cyan, ShippedHeroes.ManaSpire, new Vector3(-10f, 0f, -10f));
        TestHeroes.RunSeconds(match, 0.2f);
        UnitState hero = TestHeroes.HeroOf(match)!;
        match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(4f, 0f, -10f));
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(11f, 0f, -10f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, new Vector3(4f, 0f, -8f));
        TestHeroes.RunSeconds(match, 0.2f);

        Assert.Equal(2, Observer.Observe(match, _cyan).Areas.Count);
        AbilityAreaView seen = Assert.Single(Observer.Observe(match, _orange).Areas);
        Assert.InRange(Vector3.Distance(seen.Position, new Vector3(4f, 0f, -8f)), 0f, 1.5f);
    }

    [Fact]
    public void ACastShowsToItsTeamAndToWhoSeesTheHero()
    {
        AbilityCast cast = new(3, SideId.Cyan, Vector3.One, new EntityId(9998), new DefinitionId("double_shift"), Vector3.UnitX, new EntityId(9997));
        (Match match, EntityId home, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);
        MatchView seesAll = Observer.Observe(match, _orange);

        Assert.Equal(cast, Assert.Single(Observer.FilterEvents([cast], null, Observer.Observe(match, _cyan))));
        Assert.Empty(Observer.FilterEvents([cast], null, seesAll));
        AbilityCast onHome = cast with { Caster = hero.Id, Target = home };
        Assert.Equal(onHome, Assert.Single(Observer.FilterEvents([onHome], null, seesAll)));
        Assert.Equal(
            onHome with { Target = EntityId.None, Point = cast.Position },
            Assert.Single(Observer.FilterEvents([onHome with { Target = new EntityId(9999) }], null, seesAll)));
    }

    [Fact]
    public void ThePlacementPreviewAnswersForHeroBuildingsAsTheMatchDoes()
    {
        (Match match, EntityId home, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));

        AssertAgree(ShippedHeroes.SwitchRoom, PlacementRejection.BuildingLimitReached);
        TestHeroes.Kill(match, home);
        TestMatches.RunTicks(match, 1);
        AssertAgree(ShippedHeroes.BlastDock, PlacementRejection.OtherHeroAlive);
        AssertAgree(ShippedHeroes.SwitchRoom, PlacementRejection.None);
        TestHeroes.Kill(match, hero.Id);
        TestMatches.RunTicks(match, 1);
        AssertAgree(ShippedHeroes.BlastDock, PlacementRejection.None);

        void AssertAgree(DefinitionId building, PlacementRejection expected)
        {
            Vector3 at = new(-14f, 0f, 4f);
            Assert.Equal(expected, match.CheckPlacement(SideId.Cyan, building, at).Rejection);
            Assert.Equal(expected, PlacementPreview.Check(Observer.Observe(match, _cyan), match.Definitions, match.Settings, SideId.Cyan, building, at).Rejection);
        }
    }

    [Fact]
    public void TheWireCarriesHeroesTheirWorksAndTheirOrders()
    {
        (Match match, EntityId home, UnitState hero) = WithHero(ShippedHeroes.SwitchRoom, TestHeroes.Clankers);
        match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, hero.Position + new Vector3(2f, 0f, 0f));
        EntityId factory = match.AddBuilding(SideId.Cyan, new DefinitionId("robot_factory"), hero.Position + new Vector3(-6f, 0f, 0f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, hero.Position + new Vector3(0f, 0f, 5f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: factory);
        AbilityCast cast = new(3, SideId.Cyan, Vector3.One, hero.Id, new DefinitionId("overclock"), Vector3.UnitX, EntityId.None);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            var decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [cast]));
            Assert.Equal(view with { Fog = null }, decoded.View);
            Assert.Equal(cast, Assert.Single(decoded.Events));
            Assert.True(view.TryGetBuilding(factory, out BuildingView bursting));
            Assert.Equal(BuildingConditionFlags.Bursting, bursting.Conditions);
        }

        MatchView own = Observer.Observe(match, _cyan);
        BuildingView turret = own.Buildings.Single(building => building.Definition == ShippedHeroes.FieldTurret);
        Assert.Equal(ShippedDefinitions.Building(ShippedHeroes.FieldTurret).Magazine, turret.Detail!.Turret!.ShotsLeft);
        float stands = ShippedDefinitions.Effect<DeployBuilding>(ShippedHeroes.Foreman).Seconds;
        Assert.InRange(turret.Detail.SecondsLeft!.Value, stands - 1f, stands);

        foreach (MatchOrder order in new[]
        {
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, new Vector3(3f, 0f, 1f), EntityId.None),
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, default, factory),
            MatchOrder.ForBuilding(MatchOrderKind.ReviveHero, SideId.Cyan, home),
        })
        {
            using PacketWriter writer = new();
            OrderCodec.Write(writer, new TaggedOrder(new OrderTag(3), order));
            using PacketReader reader = new(writer.ToArray());
            MatchOrder sent = OrderCodec.Read(reader).Order;
            Assert.Equal(order with { Units = [] }, sent with { Units = [] });
            Assert.Equal(order.Units, sent.Units);
        }
    }

    [Fact]
    public void AReplayPlaysHeroOrdersBackInSync()
    {
        Match match = OnGeneratedMap(out EntityId home);
        MatchRunner runner = new(match, []);
        runner.Run(TickRate.TicksPerSecond);
        UnitState hero = TestHeroes.HeroOf(match)!;
        Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, default, match.StartingHqOf(SideId.Cyan)));
        runner.Run(TickRate.TicksPerSecond);
        Submit(MatchOrder.DebugDestroy(SideId.Cyan, hero.Id));
        runner.Run(5 * TickRate.TicksPerSecond);
        Assert.Null(TestHeroes.HeroOf(match));
        Submit(MatchOrder.ForBuilding(MatchOrderKind.ReviveHero, SideId.Cyan, home));
        runner.Run(TickRate.TicksPerSecond);
        UnitState back = Assert.IsType<UnitState>(TestHeroes.HeroOf(match));
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, OnGeneratedMap(out _));
        playback.PlayToEnd();

        Assert.Null(playback.OutOfSyncTick);
        Assert.Equal(back.Id, TestHeroes.HeroOf(playback.Match)!.Id);

        void Submit(MatchOrder order) => match.Submit(SideId.Cyan, order);
    }

    [Fact]
    public void AHeroPassesAOneCellGapAlone()
    {
        Match match = GapLayouts.WithAOneCellGap(TestDamage.WithAttackers(ShippedDefinitions.Create()));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Bulwark, new Vector3(-8f, 0f, 0.5f));

        Assert.Equal(1, TestOrders.Move(match, [hero], new Vector3(8f, 0f, 0.5f)).Accepted);
        TestHeroes.RunSeconds(match, 12f);

        Assert.InRange(match.GetUnit(hero).Position.X, 7f, 9f);
    }

    [Fact]
    public void HeroesAreThreeQuartersOfACellWideAndOtherUnitsOfASideAtMostHalf()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        HashSet<DefinitionId> creatures =
        [
            .. shipped.Modes.SelectMany(mode => mode.Glades?.Catalogue ?? []).SelectMany(glade => glade.AllEffects).SelectMany(effect => effect.Units),
            .. shipped.Modes.SelectMany(mode => mode.Events?.Catalogue ?? []).SelectMany(each => each.Contest.Walkers),
        ];
        foreach (UnitRecord unit in shipped.Units.Where(unit => !creatures.Contains(unit.Id)))
        {
            Assert.True(TestHeroes.IsHeroBody(shipped, unit) ? unit.Radius == 0.375f : unit.Radius <= 0.25f, $"{unit.Id} is {unit.Radius * 2f} m wide.");
        }
    }

    private static Match OnGeneratedMap(out EntityId home)
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, TestMapRules.Shipped()).Map!;
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map };
        Match match = new(settings, ShippedDefinitions.Create(), TestMaps.Pathfinder(map.Terrain));
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 near = Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(7f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 7f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .First(at => match.CheckPlacement(SideId.Cyan, ShippedHeroes.BlastDock, at).Rejection is PlacementRejection.None or PlacementRejection.InsufficientResources);
        home = match.AddBuilding(SideId.Cyan, ShippedHeroes.BlastDock, near);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(100, 100, 100, 100, 100));
        return match;
    }

    private static (Match Match, EntityId Home, UnitState Hero) WithHero(DefinitionId home, DefinitionId faction)
    {
        Match match = TestHeroes.Match(faction);
        EntityId building = match.AddBuilding(SideId.Cyan, home, Vector3.Zero);
        TestHeroes.RunSeconds(match, 0.5f);
        return (match, building, TestHeroes.HeroOf(match)!);
    }
}
