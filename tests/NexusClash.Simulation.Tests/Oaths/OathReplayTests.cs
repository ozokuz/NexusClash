using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Oaths;

/// <summary>A match with offers, a sworn Oath, a Piper on an Attack-move and hurt Brawlers is the same each time: played twice, from a Keyframe and from a Replay.</summary>
public sealed class OathReplayTests
{
    private const int Ticks = 20 * TickRate.TicksPerSecond;

    [Fact]
    public void TwoRunsGiveTheSameHashes() => Assert.Equal(Run().Hashes, Run().Hashes);

    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    public void AKeyframeGoesOnWithTheSameOfferAndProgress(int tick)
    {
        (List<ulong> hashes, MatchRunner runner, Dictionary<long, SimulationKeyframe> keyframes) = Run();
        Match resumed = NewMatch();

        resumed.RestoreKeyframe(keyframes[tick]);
        SideOaths oaths = TestSwearers.OathsOf(resumed);
        Assert.Equal(tick == 5 ? 3 : 0, oaths.Offers.Count);
        Assert.Equal(tick == 100, oaths.Sworn != null);
        if (tick == 5)
        {
            // The rest of the match hangs on Orders, so it only has to take the same one.
            Assert.Equal(runner.Recorder!.Orders.First(order => order.Order.Kind == MatchOrderKind.Choose).Order.Definition, oaths.Offers[0]);
            return;
        }

        while (resumed.Tick < Ticks)
        {
            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }

        Assert.Equal(runner.Match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    [Fact]
    public void AReplayPlaysTheChoiceBack()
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

    /// <summary>The Swearers on a generated Map with a Stone, their Units beside their HQ and an enemy building they walk to.</summary>
    private static Match NewMatch()
    {
        GeneratedMap map = TestMaps.Generate(TestMapSettings.Default, 4242, TestMapRules.Shipped()).Map!;
        MatchDefinitions definitions = TestSwearers.AddTo(TestMatches.Definitions());
        definitions = definitions.With(factions:
        [
            .. definitions.Factions.Select(faction => faction.Id == TestSwearers.Swearers
                ? faction with { OpeningUnits = [new OpeningUnits(TestSwearers.Brawler, 3), new OpeningUnits(TestSwearers.Piper, 1), new OpeningUnits(TestMatches.Worker, 1)] }
                : faction),
        ],
        buildings: [.. definitions.Buildings.Select(building => building.Id == TestSwearers.Stone ? building with { ConstructionSeconds = 0f } : building)]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 4242) { Map = map, Factions = [TestSwearers.Swearers, TestFactions.Clankers] };
        return new Match(settings, definitions, TestMaps.Pathfinder(map.Terrain));
    }

    private static (List<ulong> Hashes, MatchRunner Runner, Dictionary<long, SimulationKeyframe> Keyframes) Run()
    {
        MatchRunner runner = new(NewMatch(), []);
        Match match = runner.Match;
        List<ulong> hashes = [];
        Dictionary<long, SimulationKeyframe> keyframes = [];
        while (match.Tick < Ticks)
        {
            Submit(match);
            runner.Step();
            hashes.Add(match.ComputeStateHash());
            if (match.Tick is 5 or 100)
            {
                keyframes[match.Tick] = match.CaptureKeyframe();
            }
        }

        return (hashes, runner, keyframes);
    }

    private static void Submit(Match match)
    {
        const SideId cyan = SideId.Cyan;
        Vector3 hq = match.GetBuilding(match.StartingHqOf(cyan)).Position;
        switch (match.Tick)
        {
            case 0:
                BuildPlacement spot = Enumerable.Range(0, 16)
                    .Select(i => hq + new Vector3(8f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 8f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
                    .Select(at => match.CheckPlacement(cyan, TestSwearers.Stone, at))
                    .First(check => check.IsValid).Placement;
                match.Submit(cyan, MatchOrder.PlaceBuilding(cyan, TestSwearers.Stone, spot));
                break;
            case 10:
                match.Submit(cyan, MatchOrder.Choose(cyan, TestSwearers.OathsOf(match).Offers[0]));
                match.Submit(cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, cyan, [.. match.Units.Where(unit => unit.Side == cyan).Select(unit => unit.Id)], Vector3.Zero, -1f, 0.5f));
                break;
        }
    }
}
