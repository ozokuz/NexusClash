using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Hoards;

/// <summary>A fight whose level a purchase drops is the same each time: played twice, from a Keyframe and from a Replay.</summary>
public sealed class HoardReplayTests
{
    private const int Ticks = 12 * TickRate.TicksPerSecond;
    private const int PurchaseTick = 5 * TickRate.TicksPerSecond;

    [Fact]
    public void TwoRunsAKeyframeAndAReplayAllPlayTheSame()
    {
        (List<ulong> hashes, MatchRunner runner, SimulationKeyframe keyframe) = Run();
        Assert.Equal(hashes, Run().Hashes);
        Assert.Contains(runner.Match.Buildings, building => building.Definition == TestMatches.Shed);

        // Captured in the fight, just before the purchase, which it takes again here.
        Match resumed = NewMatch();
        resumed.RestoreKeyframe(keyframe);
        while (resumed.Tick < Ticks)
        {
            Submit(resumed);
            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }

        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], runner.Match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));
        ReplayPlayback playback = new(replay, NewMatch());
        playback.PlayToEnd();
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(hashes[^1], playback.Match.ComputeStateHash());
    }

    /// <summary>The Hoarders on a generated Map with 45 Wood and three Diggers, and an enemy Digger at each of theirs.</summary>
    private static Match NewMatch()
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, TestMapRules.Shipped()).Map!;
        MatchDefinitions definitions = TestHoarders.AddTo(TestMatches.Definitions());
        definitions = definitions.With(factions:
        [
            .. definitions.Factions.Select(faction => faction.Id == TestHoarders.Hoarders
                ? faction with { OpeningUnits = [new OpeningUnits(TestHoarders.Digger, 3)], OpeningGoods = ShippedGoods.Of(wood: 45) }
                : faction),
        ]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map, Factions = [TestHoarders.Hoarders, TestFactions.Clankers] };
        Match match = new(settings, definitions, TestMaps.Pathfinder(map.Terrain));
        foreach (UnitState digger in match.Units.Where(unit => unit.Definition == TestHoarders.Digger).ToList())
        {
            match.SpawnUnit(SideId.Orange, TestHoarders.Digger, digger.Position + new Vector3(0.8f, 0f, 0f));
        }

        return match;
    }

    private static (List<ulong> Hashes, MatchRunner Runner, SimulationKeyframe Keyframe) Run()
    {
        MatchRunner runner = new(NewMatch(), []);
        Match match = runner.Match;
        List<ulong> hashes = [];
        SimulationKeyframe? keyframe = null;
        while (match.Tick < Ticks)
        {
            keyframe = match.Tick == PurchaseTick ? match.CaptureKeyframe() : keyframe;
            Submit(match);
            runner.Step();
            hashes.Add(match.ComputeStateHash());
        }

        return (hashes, runner, keyframe!);
    }

    private static void Submit(Match match)
    {
        const SideId cyan = SideId.Cyan;
        if (match.Tick != PurchaseTick)
        {
            return;
        }

        Vector3 hq = match.GetBuilding(match.StartingHqOf(cyan)).Position;
        BuildPlacement spot = Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(8f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 8f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .Select(at => match.CheckPlacement(cyan, TestMatches.Shed, at))
            .First(check => check.IsValid).Placement;
        match.Submit(cyan, MatchOrder.PlaceBuilding(cyan, TestMatches.Shed, spot));
    }
}
