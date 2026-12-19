using NexusClash.Simulation;
using System.Diagnostics;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// A four-Side free-for-all with a Bot in every Seat plays out to a single winner: each Bot
/// marches on the nearest enemy Side it can reach and moves on once that Side is Defeated.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FreeForAllBotMatchTests
{
    private const int TicksPerFrame = TickRate.TicksPerSecond * 4;
    private const float MaxMatchMinutes = 25f;

    [TestCase]
    public async Task AnFfaFourBotMatchEndsWithASingleWinner()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FfaFourBotMatch" });
        var config = MatchConfig.LoadDefault();
        config.Format = MatchFormat.FreeForAllFour;
        config.Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f; // Driven by RunTicks below, many ticks per frame.

            var wall = Stopwatch.StartNew();
            int maxTicks = Mathf.CeilToInt(MaxMatchMinutes * 60f * TickRate.TicksPerSecond);
            while (!match.HasMatchEnded && match.CurrentTick < maxTicks)
            {
                match.RunTicks(TicksPerFrame);
                await runner.SimulateFrames(1);
            }

            GD.Print($"FFA-4 Bot match: {match.ElapsedSeconds / 60f:0.0} simulated minutes, {wall.Elapsed.TotalSeconds:0.0} s wall, winner {match.WinningSide}");
            AssertThat(match.HasMatchEnded)
                .OverrideFailureMessage($"FFA-4 stalled: no winner after {MaxMatchMinutes} simulated minutes")
                .IsTrue();
            AssertThat(match.WinningSide).IsNotNull();

            int standing = 0;
            foreach (SideId side in match.Sides)
            {
                Building? hq = match.GetHq(side);
                if (hq != null && GodotObject.IsInstanceValid(hq) && hq.IsAlive)
                {
                    standing++;
                }
            }

            AssertThat(standing).IsEqual(1);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
