using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Profiling;

/// <summary>
/// Profiling is opt-in, records every subsystem without double-counting, and never changes match
/// state, keyframes or state hashes.
/// </summary>
public sealed class SimulationProfilerTests
{
    [Fact]
    public void ProfilingEnabledProducesIdenticalStateHashesAndKeyframesToDisabled()
    {
        const int ticks = 600;
        MatchRunner unprofiled = BotMatches.Create(4242, MatchFormat.OneVsOne);
        MatchRunner profiled = BotMatches.Create(4242, MatchFormat.OneVsOne);
        SimulationProfiler profiler = new(ticks);
        profiled.Match.Profiler = profiler;

        Assert.Null(unprofiled.Match.Profiler);

        StateHashLog unprofiledHashes = new();
        StateHashLog profiledHashes = new();
        var viewer = Viewer.Of(SideId.Cyan);
        for (int i = 0; i < ticks; i++)
        {
            unprofiled.Step();
            profiled.Step();
            Observer.Observe(unprofiled.Match, viewer);
            Observer.Observe(profiled.Match, viewer);
            unprofiledHashes.RecordIfDue(unprofiled.Match);
            profiledHashes.RecordIfDue(profiled.Match);
        }

        Assert.Null(unprofiledHashes.FirstDifferenceFrom(profiledHashes));
        Assert.Equal(unprofiled.Match.ComputeStateHash(), profiled.Match.ComputeStateHash());
        Assert.Equal(
            unprofiled.Match.CaptureKeyframe().CopyState(),
            profiled.Match.CaptureKeyframe().CopyState());

        SimulationProfileSnapshot snapshot = profiler.Snapshot();
        Assert.Equal(ticks, snapshot.TickCount);
        Assert.True(snapshot.TotalTickMs > 0.0);
        Assert.True(snapshot.P50TickMs <= snapshot.P95TickMs);
        Assert.True(snapshot.P95TickMs <= snapshot.P99TickMs);
        Assert.True(snapshot.P99TickMs <= snapshot.MaxTickMs);
        Assert.True(snapshot.TotalMeasuredAllocatedBytes > 0);
    }

    [Fact]
    public void ProfilerCapturesAllSubsystemsWithoutDoubleCounting()
    {
        const int ticks = 180;
        MatchRunner runner = BotMatches.Create(4242, MatchFormat.OneVsOne);
        Match match = runner.Match;
        SimulationProfiler profiler = new(ticks);
        match.Profiler = profiler;

        // Spawn two opposing Combat robots within weapon range so CombatAndShots is exercised too.
        Vector3 center = match.TrySampleNavMesh(Vector3.Zero, 10f, out Vector3 sampled) ? sampled : Vector3.Zero;
        Vector3 blueSpot = match.TrySampleNavMesh(center + new Vector3(-2f, 0f, 0f), 6f, out Vector3 bs) ? bs : center;
        Vector3 orangeSpot = match.TrySampleNavMesh(center + new Vector3(2f, 0f, 0f), 6f, out Vector3 os) ? os : center;
        EntityId cyanCombat = match.SpawnUnit(SideId.Cyan, new DefinitionId("combat_robot"), blueSpot);
        EntityId orangeCombat = match.SpawnUnit(SideId.Orange, new DefinitionId("combat_robot"), orangeSpot);
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [cyanCombat], orangeCombat));

        var viewer = Viewer.Of(SideId.Cyan);
        for (int i = 0; i < ticks; i++)
        {
            runner.Step();
            Observer.Observe(match, viewer);
            if (i % 30 == 0)
            {
                match.ComputeStateHash();
            }
        }

        SimulationProfileSnapshot snapshot = profiler.Snapshot();
        Assert.Equal(ticks, snapshot.TickCount);

        double totalPercent = snapshot.Sections.Sum(section => section.PercentOfTotal);
        Assert.InRange(totalPercent, 0.0, 100.5);

        // Only a mode where Goods lie in stores has haulers, power and Carts.
        Match colony = TestColonies.Begin(haulers: null);
        SimulationProfiler colonyProfiler = new(ticks);
        colony.Profiler = colonyProfiler;
        TestMatches.RunTicks(colony, TickRate.TicksPerSecond);
        SimulationProfileSnapshot colonySnapshot = colonyProfiler.Snapshot();

        foreach (SimulationProfileSection section in System.Enum.GetValues<SimulationProfileSection>())
        {
            SimulationProfileSnapshot measured = section is SimulationProfileSection.Hauling or SimulationProfileSection.Power or SimulationProfileSection.Carts ? colonySnapshot : snapshot;
            SimulationSectionStats stats = measured.Sections.Single(s => s.Section == section);
            Assert.True(stats.CallCount > 0, $"Expected section {section} to be recorded.");
        }
    }

    [Fact]
    public void ResetClearsRecordedTicksAndSectionCounts()
    {
        SimulationProfiler profiler = new();
        profiler.BeginTick(0);
        profiler.BeginSection(SimulationProfileSection.BotAi);
        profiler.BeginSection(SimulationProfileSection.NavPathQuery);
        profiler.EndSection(SimulationProfileSection.NavPathQuery);
        profiler.EndSection(SimulationProfileSection.BotAi);
        profiler.EndTick(0);

        SimulationProfileSnapshot before = profiler.Snapshot();
        Assert.Equal(1, before.TickCount);
        Assert.Equal(1, before.Sections.Single(s => s.Section == SimulationProfileSection.BotAi).CallCount);
        Assert.Equal(1, before.Sections.Single(s => s.Section == SimulationProfileSection.NavPathQuery).CallCount);

        profiler.Reset();

        SimulationProfileSnapshot after = profiler.Snapshot();
        Assert.Equal(0, after.TickCount);
        Assert.Equal(0.0, after.TotalTickMs);
        Assert.Equal(0L, after.TotalMeasuredAllocatedBytes);
        Assert.All(after.Sections, section => Assert.Equal(0L, section.CallCount));
    }
}
