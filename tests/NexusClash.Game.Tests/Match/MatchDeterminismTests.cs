using NexusClash.Simulation;
using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Match;

/// <summary>
/// The simulation is deterministic (ADR 0009): the same Bot-vs-Bot match, played twice from the
/// same Map seed, has the same state hash every second of match time. The two runs pace their
/// ticks differently, as a Replay played at another speed would, so frame timing can't leak in.
/// Each Format is one more case calling <see cref="AssertBotMatchIsDeterministic"/>. The
/// free-for-all case also plays its first run to the end, where a single Side must stand.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchDeterminismTests
{
    // Long enough for the Bots' openings (Gatherers, Buildings, first Robots) to compound any
    // divergence; the free-for-all's full first run covers the fighting.
    private const int MatchSeconds = 165;
    // On this seed the free-for-all ends at about minute 16.
    private const float MaxFreeForAllMinutes = 40f;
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
    public async Task AFourBotFreeForAllPlaysOutTheSameEveryTimeAndEndsWithASingleWinner()
    {
        int maxTicks = Mathf.CeilToInt(MaxFreeForAllMinutes * 60f * TickRate.TicksPerSecond);
        await AssertBotMatchIsDeterministic(
            BotMatch(MatchFormat.FreeForAllFour),
            firstRunTicks: maxTicks,
            atEndOfFirstRun: AssertSingleSideStands);
    }

    /// <summary>
    /// Each Bot marches on the nearest enemy Side it can reach and moves on once that Side is
    /// Defeated, so a free-for-all ends with one Side standing.
    /// </summary>
    private static void AssertSingleSideStands(MatchController match)
    {
        GD.Print($"FFA-4 Bot match: {match.ElapsedSeconds / 60f:0.0} simulated minutes, winner {match.WinningSide}");
        AssertThat(match.HasMatchEnded)
            .OverrideFailureMessage($"FFA-4 stalled: no winner after {MaxFreeForAllMinutes} simulated minutes")
            .IsTrue();
        AssertThat(match.WinningSide).IsNotNull();

        // A Side stands while it has a finished HQ, its starting one or one it built later.
        int standing = 0;
        foreach (SideId side in match.Sides)
        {
            if (match.Simulation!.CountFinishedHqs(side) > 0)
            {
                standing++;
            }
        }

        AssertThat(standing).IsEqual(1);
    }

    /// <summary>
    /// <paramref name="format"/> with a Bot in every Seat, on plentiful starting Goods and rich
    /// Deposits so the Bots fight early.
    /// </summary>
    private static MatchSettings BotMatch(MatchFormat format)
    {
        var bots = new SeatOccupant[MatchFormats.SideCount(format)];
        Array.Fill(bots, SeatOccupant.Bot);
        return new MatchSettings(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich)
        {
            Format = format,
            Seats = MatchSeats.Of(bots),
            MapSeed = MapSeed,
        };
    }

    /// <summary>
    /// Plays <paramref name="settings"/> twice at different paces and compares their state hashes
    /// over the first <see cref="MatchSeconds"/>. The first run may go on for
    /// <paramref name="firstRunTicks"/> (it plays <see cref="MatchSeconds"/> by default), then
    /// <paramref name="atEndOfFirstRun"/> inspects its match before it is freed.
    /// </summary>
    private static async Task AssertBotMatchIsDeterministic(
        MatchSettings settings, int? firstRunTicks = null, Action<MatchController>? atEndOfFirstRun = null)
    {
        int comparedTicks = MatchSeconds * TickRate.TicksPerSecond;
        StateHashLog first = await PlayAsync(settings, ticksPerFrame: 45, firstRunTicks ?? comparedTicks, atEndOfFirstRun);
        StateHashLog second = await PlayAsync(settings, ticksPerFrame: 8, comparedTicks);

        int expectedEntries = comparedTicks / first.IntervalTicks;
        AssertThat(first.Entries.Count).IsGreaterEqual(expectedEntries);
        AssertThat(second.Entries.Count).IsEqual(expectedEntries);
        StateHashEntry? difference = first.FirstDifferenceFrom(second);
        AssertThat(difference.HasValue)
            .OverrideFailureMessage($"The two runs diverged by tick {difference?.Tick}.")
            .IsFalse();
    }

    /// <summary>
    /// Plays <paramref name="settings"/> for <paramref name="totalTicks"/> or until it ends,
    /// running <paramref name="ticksPerFrame"/> ticks between frames, hands the match to
    /// <paramref name="atEnd"/> and returns its state hashes.
    /// </summary>
    private static async Task<StateHashLog> PlayAsync(
        MatchSettings settings, int ticksPerFrame, int totalTicks, Action<MatchController>? atEnd = null)
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        SceneRoutes.LoadMatchScene(settings);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeterminismScene" });
        var nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);

        try
        {
            MatchController match = nav.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f;
            StateHashLog log = new();
            void Record(MatchController ticked) => log.RecordIfDue(ticked.Simulation!);
            match.TickCompleted += Record;
            await runner.SimulateFrames(2);

            while (match.CurrentTick < totalTicks && !match.HasMatchEnded)
            {
                match.RunTicks((int)System.Math.Min(ticksPerFrame, totalTicks - match.CurrentTick));
                await runner.SimulateFrames(1);
            }

            match.TickCompleted -= Record;
            atEnd?.Invoke(match);
            return log;
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }
}
