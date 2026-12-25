using NexusClash.Simulation;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Match;

/// <summary>
/// At 8× a Bot-vs-Bot match runs eight ticks per frame and plays out exactly as at 1×: the same
/// Stockpiles, Units and buildings, with no production overshot or skipped.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PlaybackSpeedBotMatchTests
{
    private const int TotalTicks = TickRate.TicksPerSecond * 40;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    /// <summary>Where a match ended: everything but Unit positions, the positions in spawn order, and the state hash.</summary>
    private sealed record MatchOutcome(string Summary, List<Vector3> UnitPositions, ulong StateHash);

    [TestCase(Timeout = 120000)]
    public async Task EightTimesSpeedPlaysABotMatchOutTheSameAsNormalSpeed()
    {
        MatchOutcome normal = await PlayBotMatchAsync(ticksPerFrame: 1);
        MatchOutcome eightTimes = await PlayBotMatchAsync(ticksPerFrame: 8);

        AssertThat(eightTimes.Summary).IsEqual(normal.Summary);
        AssertThat(eightTimes.UnitPositions.Count).IsEqual(normal.UnitPositions.Count);
        // Avoidance resolves inside the tick (#128), so every Unit stands exactly where it did.
        for (int i = 0; i < normal.UnitPositions.Count; i++)
        {
            AssertThat(eightTimes.UnitPositions[i] == normal.UnitPositions[i]).IsTrue();
        }

        AssertThat(eightTimes.StateHash).IsEqual(normal.StateHash);
    }

    /// <summary>Plays <see cref="TotalTicks"/> ticks of a Bot-vs-Bot match and describes where it ended.</summary>
    private static async Task<MatchOutcome> PlayBotMatchAsync(int ticksPerFrame)
    {
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { Seats = MatchSeats.BotVsBot });
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "BotMatchSpeedScene" });
        Node3D host = new() { Name = "BotMatchSpeedHost" };
        runner.Scene().AddChild(host);

        try
        {
            var nav = NavSceneRoot.Instantiate();
            nav.MatchController.RecordedEventSeed = 1; // Every match draws its own otherwise, and that is part of the state hash.
            host.AddChild(nav);
            MatchController match = nav.MatchController;
            match.InitializeMatch();
            // The test feeds the ticks itself: ticksPerFrame per drawn frame, as the clock does at that speed.
            match.SimulationSpeed = 0f;
            await runner.SimulateFrames(1);

            for (int run = 0; run < TotalTicks; run += ticksPerFrame)
            {
                match.RunTicks(ticksPerFrame);
                match._Process(1.0 / 60.0);
            }

            await runner.SimulateFrames(1);

            AssertThat(match.CurrentTick).IsEqual(TotalTicks);
            return Describe(match);
        }
        finally
        {
            host.GetParent()?.RemoveChild(host);
            host.Free();
            runner.Scene().QueueFree();
        }
    }

    private static MatchOutcome Describe(MatchController match)
    {
        StringBuilder text = new();
        List<Vector3> positions = new();
        foreach (SideId side in match.SideIds)
        {
            SideState state = match.GetSide(side);
            GoodAmounts goods = match.GoodsOf(state.Side);
            text.Append($"{side}: wood {goods.Wood} ore {goods.Ore} crystal {goods.Crystal} metal {goods.Metal} ammo {goods.Ammo}\n");

            List<string> buildings = new();
            foreach (Building building in state.Buildings)
            {
                buildings.Add($"{building.Type}@{Round(building.GlobalPosition)} hp {building.CurrentHp}");
            }

            buildings.Sort();
            text.Append(" buildings ").AppendJoin(", ", buildings).Append('\n');

            text.Append(" units");
            foreach (Unit unit in state.Units)
            {
                text.Append($" {unit.Type} hp {unit.CurrentHp},");
                positions.Add(unit.GlobalPosition);
            }
            text.Append('\n');
        }
        return new MatchOutcome(text.ToString(), positions, match.ComputeStateHash());
    }

    private static string Round(Vector3 position) => $"({position.X:0.00}, {position.Z:0.00})";
}
