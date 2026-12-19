using NexusClash.Simulation;
using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The simulation is deterministic (ADR 0009): the same Bot-vs-Bot match, played twice from the
/// same Map seed, has the same state hash every second of match time. The two runs pace their
/// ticks differently, as a Replay played at another speed would, so frame timing can't leak in.
/// Each Format is one more case calling <see cref="AssertBotMatchIsDeterministic"/>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchDeterminismTests
{
    // Long enough for both Bots' first attacks: on plentiful starting Goods and rich Deposits they
    // meet in the middle around minute five.
    private const int MatchSeconds = 420;
    private const int MapSeed = 1_282_026;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
    }

    [TestCase]
    public async Task ABotVsBotDuelPlaysOutTheSameEveryTime()
    {
        await AssertBotMatchIsDeterministic(BotMatch(MatchFormat.OneVsOne));
    }

    [TestCase]
    public async Task AFourBotFreeForAllPlaysOutTheSameEveryTime()
    {
        await AssertBotMatchIsDeterministic(BotMatch(MatchFormat.FreeForAllFour));
    }

    /// <summary>
    /// <paramref name="format"/> with a Bot in every Seat, on plentiful starting Goods and rich
    /// Deposits so the Bots fight early.
    /// </summary>
    private static MatchSettings BotMatch(MatchFormat format)
    {
        SeatOccupant[] bots = new SeatOccupant[MatchFormats.SideCount(format)];
        Array.Fill(bots, SeatOccupant.Bot);
        return new MatchSettings(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich)
        {
            Format = format,
            Seats = MatchSeats.Of(bots),
            MapSeed = MapSeed,
        };
    }

    private static async Task AssertBotMatchIsDeterministic(MatchSettings settings)
    {
        StateHashLog first = await PlayAsync(settings, ticksPerFrame: 8);
        StateHashLog second = await PlayAsync(settings, ticksPerFrame: 45);

        int expectedEntries = MatchSeconds * SimulationClock.TicksPerSecond / first.IntervalTicks;
        AssertThat(first.Entries.Count).IsEqual(expectedEntries);
        AssertThat(second.Entries.Count).IsEqual(expectedEntries);
        StateHashEntry? difference = first.FirstDifferenceFrom(second);
        AssertThat(difference.HasValue)
            .OverrideFailureMessage($"The two runs diverged by tick {difference?.Tick}.")
            .IsFalse();
    }

    /// <summary>
    /// Plays <paramref name="settings"/> for <see cref="MatchSeconds"/> of match time, running
    /// <paramref name="ticksPerFrame"/> ticks between frames, and returns its state hashes.
    /// </summary>
    private static async Task<StateHashLog> PlayAsync(MatchSettings settings, int ticksPerFrame)
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        SceneRoutes.LoadMatchScene(settings);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeterminismScene" });
        NavSceneRoot nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);

        try
        {
            MatchController match = nav.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f;
            StateHashLog log = new();
            log.Attach(match);
            await runner.SimulateFrames(2);

            int totalTicks = MatchSeconds * SimulationClock.TicksPerSecond;
            while (match.CurrentTick < totalTicks && !match.HasMatchEnded)
            {
                match.RunTicks((int)System.Math.Min(ticksPerFrame, totalTicks - match.CurrentTick));
                await runner.SimulateFrames(1);
            }

            log.Detach();
            return log;
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }
}
