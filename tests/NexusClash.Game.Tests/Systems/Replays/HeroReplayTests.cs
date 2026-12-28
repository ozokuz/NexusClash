using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>A Replay of a match with a Hero in it plays its abilities back as they went.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HeroReplayTests
{
    private const int RecordedSeconds = 50;

    private readonly Dictionary<FactionDefinition, Godot.Collections.Dictionary<string, int>> _openingGoods = [];

    /// <summary>A Hero building costs Metal or Scrap, which no Side starts with, and a recording can't be given any: it holds only Orders.</summary>
    [BeforeTest]
    public void SetUp()
    {
        Open("clankers", new() { ["wood"] = 200, ["ore"] = 200, ["crystal"] = 50, ["metal"] = 50, ["ammo"] = 24 });
        Open("snaggletooths", new() { ["wood"] = 200, ["ore"] = 200, ["crystal"] = 50, ["scrap"] = 100 });
        Open("cinderhoard", new() { ["wood"] = 200, ["ore"] = 200, ["crystal"] = 50, ["metal"] = 50 });
        Open("gorrakai", new() { ["wood"] = 200, ["ore"] = 200, ["metal"] = 50 });
        Open("blackquill", new() { ["wood"] = 200, ["ore"] = 200, ["metal"] = 50, ["shinies"] = 50 });
        Open("combhold", new() { ["wood"] = 200, ["ore"] = 200, ["crystal"] = 50, ["metal"] = 50 });
    }

    [AfterTest]
    public void TearDown()
    {
        foreach ((FactionDefinition faction, Godot.Collections.Dictionary<string, int> goods) in _openingGoods)
        {
            faction.OpeningGoods = goods;
        }

        _openingGoods.Clear();
        TestSceneRoutes.Reset();
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAHerosAbilitiesBackInSync() => await PlaysBackInSync((_, hero) =>
    [
        MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat),
        MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (hero.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics()),
    ]);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAHeroLeavingItsBodyBackInSync() => await PlaysBackInSync(
        (_, hero) =>
        [
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, (hero.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics()),
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (hero.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics()),
        ],
        "snaggletooths",
        HeroIds.WalkerShed);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysABombABarrelAndASiteTakenApartBackInSync()
    {
        await PlaysBackInSync(
            (match, hero) =>
            {
                Vector3 at = hero.GlobalPosition;
                EntityId worker = BringAnEnemyNear(match, at);
                Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Orange, BuildingIds.Turret, at + new Vector3(2f, 0f, 0f));
                match.Submit(LanTestHelper.PlaceNear(match, SideId.Orange, BuildingIds.Turret, spot));
                OrderOutcome site = TestTicks.ApplyOrders(match);
                AssertThat(site.Succeeded).IsTrue();
                match.RunTicks(2);
                return
                [
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: site.Created),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: worker),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (at + new Vector3(3f, 0f, 3f)).ToNumerics()),
                ];
            },
            "snaggletooths",
            HeroIds.BangHut,
            seconds: 110);
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAChallengeARoarAndAChangedOathBackInSync()
    {
        await PlaysBackInSync(
            (match, hero) =>
            {
                Vector3 at = hero.GlobalPosition;
                Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, Orcs.MootStone, at + new Vector3(6f, 0f, 0f));
                Build(match, Orcs.MootStone, spot);
                SideOaths oaths = match.Simulation!.OathsOf(SideId.Cyan)!;
                for (int second = 0; second < 40 && oaths.Offers.Count == 0; second++)
                {
                    match.RunTicks(TickRate.TicksPerSecond);
                }

                EntityId enemy = BringAnEnemyNear(match, at);
                match.Submit(MatchOrder.Choose(SideId.Cyan, oaths.Offers[0]));
                match.RunTicks(1);
                return
                [
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: enemy),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, choice: 2),
                ];
            },
            "gorrakai",
            HeroIds.TuskHall,
            seconds: 140);
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysADrumABrokenBeatAndAMootBackInSync()
    {
        await PlaysBackInSync(
            (match, hero) =>
            {
                Vector3 at = hero.GlobalPosition;
                Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, Orcs.FightingRing, at + new Vector3(6f, 0f, 0f));
                EntityId ring = Build(match, Orcs.FightingRing, spot);
                for (int second = 0; second < 60 && !match.Simulation!.GetBuilding(ring).IsOperational; second++)
                {
                    match.RunTicks(TickRate.TicksPerSecond);
                }

                BringAnEnemyNear(match, at);
                match.Submit(MatchOrder.Retrain(SideId.Cyan, [NearestWorker(match, hero)], ring, Orcs.Cleaver));
                AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
                for (int second = 0; second < 30 && !match.GetUnits(SideId.Cyan).Any(unit => unit.Type == Orcs.Cleaver); second++)
                {
                    match.RunTicks(TickRate.TicksPerSecond);
                }

                return
                [
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat),
                ];
            },
            "gorrakai",
            HeroIds.GreatDrum,
            seconds: 170);
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAnAirliftDragonfireAndAFlightBackInSync()
    {
        await PlaysBackInSync(
            (match, hero) =>
            {
                EntityId deposit = match.Simulation!.Deposits.First(each => match.Simulation.Fog.IsDepositVisible(SideId.Cyan, each.Id)).Id;
                match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: deposit));
                AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
                match.RunTicks(7 * TickRate.TicksPerSecond);
                System.Numerics.Vector3 at = match.Simulation.GetUnit(hero.Id).Position;
                return
                [
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, at + new System.Numerics.Vector3(3f, 0f, 3f)),
                    MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, at + new System.Numerics.Vector3(3f, 0f, 3f)),
                ];
            },
            "cinderhoard",
            HeroIds.VolcanoNest,
            seconds: 70,
            castsBefore: 1);
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysATrapASpentHoardAndTaxesBackInSync() => await PlaysBackInSync(
        (match, hero) =>
        {
            Vector3 at = hero.GlobalPosition;
            EntityId enemy = BringAnEnemyNear(match, at);
            return
            [
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, TestUnits.PositionOf(match, enemy).ToNumerics()),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, choice: 2),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support),
            ];
        },
        "cinderhoard",
        HeroIds.TaxVault,
        seconds: 110);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAFlurryASwingAndABrokenBuildingBackInSync() => await PlaysBackInSync(
        (match, hero) =>
        {
            EntityId enemy = BringAnEnemyNear(match, hero.GlobalPosition);
            Vector3 at = hero.GlobalPosition;
            Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Orange, BuildingIds.WoodStation, at + new Vector3(2f, 0f, 0f));
            match.Submit(LanTestHelper.PlaceNear(match, SideId.Orange, BuildingIds.WoodStation, spot));
            OrderOutcome station = TestTicks.ApplyOrders(match);
            AssertThat(station.Succeeded).IsTrue();
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Orange, [enemy], station.Created));
            for (int second = 0; second < 60 && !match.Simulation!.GetBuilding(station.Created).IsOperational; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            match.Submit(TestUnits.Move(SideId.Orange, [enemy], at));
            match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, match.Simulation!.GetBuilding(station.Created).Position));
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            match.RunTicks(3 * TickRate.TicksPerSecond);
            return
            [
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: station.Created),
            ];
        },
        "blackquill",
        HeroIds.WreckedProw,
        seconds: 150,
        castsBefore: 1);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAJellyASwarmAndADecreeBackInSync() => await PlaysBackInSync(
        (match, hero) =>
        [
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: NearestWorker(match, hero)),
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, target: BringAnEnemyNear(match, hero.GlobalPosition)),
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: match.PlayerHq!.Id),
        ],
        "combhold",
        HeroIds.QueenCell,
        seconds: 110);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysKnivesAFlockSentOnAndACounterfeitBackInSync() => await PlaysBackInSync(
        (match, hero) =>
        {
            Vector3 at = hero.GlobalPosition;
            BringAnEnemyNear(match, at);
            Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Orange, BuildingIds.MetalFactory, at + new Vector3(5f, 0f, 0f));
            match.Submit(LanTestHelper.PlaceNear(match, SideId.Orange, BuildingIds.MetalFactory, spot));
            EntityId site = TestTicks.ApplyOrders(match).Created;
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Orange, [.. TestUnits.Of(match, SideId.Orange).Select(unit => unit.Id)], site));
            for (int second = 0; second < 120 && match.Simulation!.GetBuilding(site).IsUnderConstruction; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (at + new Vector3(3f, 0f, 3f)).ToNumerics()));
            match.RunTicks(TickRate.TicksPerSecond);
            return
            [
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, spot.ToNumerics()),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (at + new Vector3(-3f, 0f, 3f)).ToNumerics()),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: site),
            ];
        },
        "blackquill",
        HeroIds.BackRoom,
        seconds: 170,
        castsBefore: 1);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysALanceATauntAndASealedBuildingBackInSync() => await PlaysBackInSync(
        (match, hero) =>
        {
            EntityId enemy = BringAnEnemyNear(match, hero.GlobalPosition);
            return
            [
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, target: match.GetBuildings(SideId.Cyan).Single(building => building.Type == HeroIds.WaxGate).Id),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat),
                MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: enemy),
            ];
        },
        "combhold",
        HeroIds.WaxGate,
        seconds: 110);

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysCastsOnAUnitAndWithAChoiceBackInSync()
    {
        using IDisposable caster = TestCasterHero.Install();
        await PlaysBackInSync((match, hero) =>
        [
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: NearestWorker(match, hero)),
            MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.Support, (hero.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics(), choice: 2),
        ]);
    }

    /// <summary>Records a match in which the Hero, once it is there, gets the <paramref name="casts"/>, all of which must go off, and plays it back.</summary>
    /// <param name="castsBefore">How many <paramref name="casts"/> ordered itself before it returned the others.</param>
    private static async Task PlaysBackInSync(Func<MatchController, Unit, MatchOrder[]> casts, string faction = "clankers", DefinitionId? heroHome = null, int seconds = RecordedSeconds, int castsBefore = 0)
    {
        using OpenCountry country = new();
        int castCount = 0;
        DefinitionId home = heroHome ?? HeroIds.SwitchRoom;
        MatchSettings settings = ReplayTestMatches.BotDuel(mapSeed: 7171) with { Seats = MatchSeats.HostVsBot, Factions = [new DefinitionId(faction), new DefinitionId("clankers")] };
        Replay replay = await ReplayTestMatches.RecordAsync(settings, seconds, match =>
        {
            Vector3 hq = match.PlayerHq!.GlobalPosition;
            Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, home, hq + new Vector3(9f, 0f, 0f));
            Build(match, home, spot);
            for (int second = 0; second < 40 && HeroOf(match) == null; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            Unit hero = HeroOf(match)!;
            MatchOrder[] orders = casts(match, hero);
            castCount = castsBefore + orders.Length;
            foreach (MatchOrder order in orders)
            {
                match.Submit(order);
            }

            match.RunTicks(2);
            HeroUnitView cooldowns = match.LastView!.Units.Single(unit => unit.Id == hero.Id).Detail!.Hero!;
            AssertThat(orders.All(order => cooldowns.CooldownOf(order.Slot) > 0f || cooldowns.GoodsToRebuild > 0)).IsTrue();
        });
        AssertThat(replay.Orders.Count(order => order.Order.Kind == MatchOrderKind.CastAbility)).IsEqual(castCount);

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay);

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(outcome.ReachedTick).IsEqual(replay.Header.LengthTicks);
    }

    /// <summary>Has all of Cyan's Workers build <paramref name="building"/> at <paramref name="spot"/>, and returns the site.</summary>
    private static EntityId Build(MatchController match, DefinitionId building, Vector3 spot)
    {
        match.Submit(LanTestHelper.PlaceNear(match, SideId.Cyan, building, spot));
        OrderOutcome placed = TestTicks.ApplyOrders(match);
        AssertThat(placed.Succeeded).IsTrue();
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, [.. match.GetUnits(SideId.Cyan).Where(unit => unit.Definition is { IsHero: false }).Select(unit => unit.Id)], placed.Created));
        return placed.Created;
    }

    /// <summary>Stops the enemy's Bot and has one of its Workers walk up to <paramref name="at"/>.</summary>
    private static EntityId BringAnEnemyNear(MatchController match, Vector3 at)
    {
        EntityId worker = TestUnits.Of(match, SideId.Orange)[0].Id;
        match.SetBotEnabled(false);
        match.Submit(TestUnits.Move(SideId.Orange, [worker], at + new Vector3(2f, 0f, 2f)));
        for (int second = 0; second < 60 && TestUnits.PositionOf(match, worker).DistanceTo(at) > 6f; second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }

        return worker;
    }

    private void Open(string id, Godot.Collections.Dictionary<string, int> goods)
    {
        FactionDefinition faction = MatchConfig.LoadDefaultRules().FactionCatalog!.Factions.Single(each => each.Id == id);
        _openingGoods[faction] = faction.OpeningGoods;
        faction.OpeningGoods = goods;
    }

    private static EntityId NearestWorker(MatchController match, Unit hero) => match.GetUnits(SideId.Cyan)
        .Where(unit => unit.Definition is { IsHero: false }).MinBy(unit => unit.GetHorizontalDistanceToEdge(hero.GlobalPosition))!.Id;

    private static Unit? HeroOf(MatchController match) => match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
}
