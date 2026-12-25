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
using NexusClash.Tests.Shared;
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

    private FactionDefinition _clankers = null!;
    private Godot.Collections.Dictionary<string, int> _openingGoods = null!;

    /// <summary>A Hero building costs Metal, which no Side starts with, and a recording can't be given any: it holds only Orders.</summary>
    [BeforeTest]
    public void SetUp()
    {
        _clankers = MatchConfig.LoadDefaultRules().FactionCatalog!.Factions.Single(faction => faction.Id == "clankers");
        _openingGoods = _clankers.OpeningGoods;
        _clankers.OpeningGoods = new() { ["wood"] = 200, ["ore"] = 200, ["crystal"] = 50, ["metal"] = 50, ["ammo"] = 24 };
    }

    [AfterTest]
    public void TearDown()
    {
        _clankers.OpeningGoods = _openingGoods;
        TestSceneRoutes.Reset();
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayPlaysAHerosAbilitiesBackInSync()
    {
        MatchSettings settings = ReplayTestMatches.BotDuel(mapSeed: 7171) with { Seats = MatchSeats.HostVsBot };
        Replay replay = await ReplayTestMatches.RecordAsync(settings, RecordedSeconds, match =>
        {
            Vector3 hq = match.PlayerHq!.GlobalPosition;
            Vector3 spot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, HeroIds.SwitchRoom, hq + new Vector3(9f, 0f, 0f));
            match.Submit(LanTestHelper.PlaceNear(match, SideId.Cyan, HeroIds.SwitchRoom, spot));
            OrderOutcome placed = TestTicks.ApplyOrders(match);
            AssertThat(placed.Succeeded).IsTrue();
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Cyan, [.. match.GetUnits(SideId.Cyan).Select(unit => unit.Id)], placed.Created));
            for (int second = 0; second < 40 && HeroOf(match) == null; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            Unit hero = HeroOf(match)!;
            Vector3 aim = hero.GlobalPosition;
            match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat));
            match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, (aim + new Vector3(3f, 0f, 3f)).ToNumerics()));
            match.RunTicks(2);
            AssertThat(match.LastView!.Units.Single(unit => unit.Id == hero.Id).Detail!.Hero!.CooldownOf(AbilitySlot.SecondCombat)).IsGreater(0f);
        });
        AssertThat(replay.Orders.Count(order => order.Order.Kind == MatchOrderKind.CastAbility)).IsEqual(2);

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay);

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(outcome.ReachedTick).IsEqual(replay.Header.LengthTicks);
    }

    private static Unit? HeroOf(MatchController match) => match.GetUnits(SideId.Cyan).FirstOrDefault(unit => unit.Definition is { IsHero: true });
}
