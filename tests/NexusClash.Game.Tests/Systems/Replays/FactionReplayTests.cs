using System;
using System.Threading.Tasks;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Replays;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>A Replay of a match between two Factions plays back in the match scene, each Side with its own.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FactionReplayTests
{
    private const int RecordedSeconds = 60;

    private IDisposable? _secondFaction;

    [BeforeTest]
    public void SetUp() => _secondFaction = SecondFaction.Install();

    [AfterTest]
    public void TearDown()
    {
        TestSceneRoutes.Reset();
        _secondFaction?.Dispose();
    }

    [TestCase("test_homesteaders", "Homesteaders", "test_homestead", Timeout = 120000)]
    [TestCase("elarans", "Elarans", "elaran_hq", Timeout = 120000)]
    [TestCase("snaggletooths", "Snaggletooths", "goblin_hq", Timeout = 120000)]
    [TestCase("gorrakai", "Gorrakai", "orc_hq", Timeout = 120000)]
    [TestCase("cinderhoard", "Cinderhoard", "kobold_hq", Timeout = 120000)]
    [TestCase("blackquill", "Blackquill", "crow_hq", Timeout = 120000)]
    [TestCase("combhold", "Combhold", "bee_hq", Timeout = 120000)]
    public async Task AReplayOfTwoFactionsPlaysBackInSync(string faction, string name, string hq)
    {
        MatchSettings settings = ReplayTestMatches.BotDuel(mapSeed: 7171) with
        {
            Factions = [SecondFaction.Clankers, new DefinitionId(faction)],
        };
        Replay replay = await ReplayTestMatches.RecordAsync(settings, RecordedSeconds);
        AssertThat(string.Join(" ", replay.Header.Factions)).IsEqual($"clankers {faction}");

        string[] shown = [];
        string[] hqs = [];
        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay);
        await ReplayTestMatches.PlayAsync(replay, inspect: nav =>
        {
            shown = Array.ConvertAll([SideId.Cyan, SideId.Orange], side =>
            {
                nav.Hud!.WatchedSide.Toggle(side);
                return nav.Hud.WatchedSide.FactionName;
            });
            hqs = Array.ConvertAll([SideId.Cyan, SideId.Orange], side => $"{nav.MatchController.GetHq(side)!.Name}: {nav.MatchController.GetHq(side)!.Type}");
        });

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(outcome.ReachedTick).IsEqual(replay.Header.LengthTicks);
        AssertThat(shown).IsEqual(new[] { "Clankers", name });
        AssertThat(hqs).IsEqual(new[] { "PlayerHQ: hq", $"OrangeHQ: {hq}" });
    }
}
