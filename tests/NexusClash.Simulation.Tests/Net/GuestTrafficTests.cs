using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Net;

/// <summary>What a Guest is sent stays within its budget where there is most to send: the largest Map full of trees, all of them known, and 200 Units under way.</summary>
public sealed class GuestTrafficTests(ITestOutputHelper output)
{
    /// <summary>The most a Guest may be sent in a second at normal speed, in bytes (docs/spec.md, "LAN").</summary>
    private const int Budget = 1024 * 1024;

    private const int Trees = 2150;

    [Fact]
    public void TheLargestMapFullOfTreesStaysWithinTheBudgetAlsoWhileManyFall()
    {
        const int Seconds = 1;
        MatchRunner runner = ManyDeposits.Declare(new DefinitionId("short_combat"), Trees, StageScenarios.DefaultSeed, marchers: 100).Build().Runner;
        Match match = runner.Match;
        runner.Run(TickRate.TicksPerSecond);
        match.Fog.ExploreAll(SideId.Orange);
        Line line = new(Viewer.Of(SideId.Orange));
        Line spectator = new(Viewer.Spectator);
        int joining = line.Send(match);
        spectator.Send(match);
        int watching = 0;
        int quiet = 0;
        int felling = 0;
        for (int tick = 0; tick < 2 * Seconds * TickRate.TicksPerSecond; tick++)
        {
            bool isFelling = tick >= Seconds * TickRate.TicksPerSecond;
            if (isFelling && tick % 10 == 0)
            {
                ManyDeposits.FellAtOnce(match, count: 24, round: tick / 10);
            }

            TickEvent[] events = [.. runner.Step().Events];
            int bytes = line.Send(match, events);
            quiet += isFelling ? 0 : bytes;
            felling += isFelling ? bytes : 0;
            watching += isFelling ? spectator.Send(match, events) : 0;
        }

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Orange));
        int rest = MatchSnapshot.Encode(view with { Deposits = [] }, []).Length;
        output.WriteLine($"{view.Deposits.Count} Deposits known, {view.Deposits.Count(deposit => deposit.IsVisible)} in sight. Joining: {joining / 1024.0:0.0} KiB. "
            + $"A second: {quiet / Seconds / 1024.0:0.0} KiB, {felling / Seconds / 1024.0:0.0} KiB while 72 trees fall in it. A Spectator of both Sides: {watching / Seconds / 1024.0:0.0} KiB. Without Deposits {rest * TickRate.TicksPerSecond / 1024.0:0.0} KiB.");
        Assert.True(view.Deposits.Count > Trees * 0.9f);
        Assert.InRange(quiet / Seconds, 1, Budget);
        Assert.InRange(felling / Seconds, 1, Budget);
    }

    private sealed class Line(Viewer viewer)
    {
        private readonly SnapshotOutbox _host = new();

        public int Send(Match match, params TickEvent[] events)
        {
            MatchView view = Observer.Observe(match, viewer);
            _host.Begin([1]);
            return _host.Next(1, view, [.. Observer.FilterEvents(events, null, match, view.Viewer)]).Length;
        }
    }
}
