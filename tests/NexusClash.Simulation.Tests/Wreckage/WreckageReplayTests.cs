using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Wreckage;

/// <summary>A match with a wreck, a Pile carried off, a Cranked building and its explosion is the same each time: played twice, from a Keyframe and from a Replay.</summary>
public sealed class WreckageReplayTests
{
    /// <summary>Past the explosion, a third of a hundred seconds after the Crank goes on.</summary>
    private const int Ticks = 38 * TickRate.TicksPerSecond;

    [Fact]
    public void TwoRunsGiveTheSameHashes() => Assert.Equal(Run().Hashes, Run().Hashes);

    [Fact]
    public void AKeyframeFromTheMiddleGoesOnTheSameWay()
    {
        (List<ulong> hashes, MatchRunner runner, SimulationKeyframe middle) = Run();
        Match resumed = NewMatch();

        resumed.RestoreKeyframe(middle);
        Assert.Contains(resumed.Buildings, building => building.IsCranked);
        Assert.Contains(resumed.Units, unit => unit.Gathering is { Pile.IsNone: false });
        while (resumed.Tick < Ticks)
        {
            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }

        Assert.Equal(runner.Match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    [Fact]
    public void AReplayPlaysItsPileAndCrankOrdersBack()
    {
        MatchRunner runner = Run().Runner;
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], runner.Match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, NewMatch());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(runner.Match.ComputeStateHash(), playback.Match.ComputeStateHash());
    }

    /// <summary>The Tinkers against the Clankers on a generated Map; Shacks stand as soon as they are placed.</summary>
    private static Match NewMatch()
    {
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.Default, 4242, TestMapRules.Shipped()).Map!;
        MatchDefinitions definitions = TestTinkers.AddTo(ShippedDefinitions.Create());
        definitions = definitions.With(buildings: [.. definitions.Buildings.Select(b => b.Id == TestTinkers.Shack ? b with { ConstructionSeconds = 0f } : b)]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map, Factions = [TestTinkers.Tinkers, TestFactions.Clankers] };
        return new Match(settings, definitions, new DotRecastPathfinder(map.Terrain));
    }

    /// <summary>Cyan loses one of its two Tinkers, sends the other for its Scrap, and Cranks a Shack until it explodes. The Keyframe is from while both go on.</summary>
    private static (List<ulong> Hashes, MatchRunner Runner, SimulationKeyframe Middle) Run()
    {
        MatchRunner runner = new(NewMatch(), []);
        Match match = runner.Match;
        List<ulong> hashes = [];
        SimulationKeyframe? middle = null;
        bool exploded = false;
        while (match.Tick < Ticks)
        {
            Submit(match);
            exploded |= runner.Step().Events.OfType<BuildingExploded>().Any();
            hashes.Add(match.ComputeStateHash());
            if (match.Tick == 20)
            {
                middle = match.CaptureKeyframe();
            }
        }

        Assert.True(exploded);
        return (hashes, runner, middle!);
    }

    private static void Submit(Match match)
    {
        const SideId cyan = SideId.Cyan;
        switch (match.Tick)
        {
            case 0:
                match.Submit(cyan, MatchOrder.DebugDestroy(cyan, match.Units.First(unit => unit.Side == cyan).Id));
                match.Submit(cyan, MatchOrder.PlaceBuilding(cyan, TestTinkers.Shack, FreeSpot(match)));
                break;
            case 2:
                match.Submit(cyan, MatchOrder.ForUnits(MatchOrderKind.GatherPile, cyan, [match.Units.First(unit => unit.Side == cyan).Id], Assert.Single(match.Piles).Id));
                match.Submit(cyan, MatchOrder.SetCranked(cyan, match.Buildings.First(building => building.Definition == TestTinkers.Shack).Id, true));
                break;
        }
    }

    private static BuildPlacement FreeSpot(Match match)
    {
        Vector3 hq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        return Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(8f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 8f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .Select(at => match.CheckPlacement(SideId.Cyan, TestTinkers.Shack, at))
            .First(check => check.IsValid).Placement;
    }
}
