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
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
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
                EntityId worker = TestUnits.Of(match, SideId.Orange)[0].Id;
                match.SetBotEnabled(false);
                match.Submit(TestUnits.Move(SideId.Orange, [worker], at + new Vector3(2f, 0f, 2f)));
                for (int second = 0; second < 60 && TestUnits.PositionOf(match, worker).DistanceTo(at) > 6f; second++)
                {
                    match.RunTicks(TickRate.TicksPerSecond);
                }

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
    private static async Task PlaysBackInSync(Func<MatchController, Unit, MatchOrder[]> casts, string faction = "clankers", DefinitionId? heroHome = null, int seconds = RecordedSeconds)
    {
        int castCount = 0;
        DefinitionId home = heroHome ?? HeroIds.SwitchRoom;
        MatchSettings settings = ReplayTestMatches.BotDuel(mapSeed: 7171) with { Seats = MatchSeats.HostVsBot, Factions = [new DefinitionId(faction), new DefinitionId("clankers")] };
        Replay replay = await ReplayTestMatches.RecordAsync(settings, seconds, match =>
        {
            Vector3 hq = match.PlayerHq!.GlobalPosition;
            Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, home, hq + new Vector3(9f, 0f, 0f));
            match.Submit(LanTestHelper.PlaceNear(match, SideId.Cyan, home, spot));
            OrderOutcome placed = TestTicks.ApplyOrders(match);
            AssertThat(placed.Succeeded).IsTrue();
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, [.. match.GetUnits(SideId.Cyan).Select(unit => unit.Id)], placed.Created));
            for (int second = 0; second < 40 && HeroOf(match) == null; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            Unit hero = HeroOf(match)!;
            MatchOrder[] orders = casts(match, hero);
            castCount = orders.Length;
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
