using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Net;

/// <summary>What a Guest is sent of the Deposits: only changes, from which it has the same as the Host's view of its Team, and nothing its Team hasn't seen.</summary>
public sealed class GuestSnapshotTests
{
    private const ulong Early = 2;
    private const ulong Late = 3;

    private static readonly Vector3 _west = new(-12f, 0f, 0f);
    private static readonly Vector3 _east = new(12f, 0f, 0f);
    private static readonly Vector3 _away = new(0f, 0f, 14f);
    private static readonly DepositGrowthRecord _growth = new() { HealthyShare = 0.25f, RefillSeconds = 15f, SlowRefillSeconds = 10f, ReturnSeconds = 5f, ReturnShare = 0.1f, SteadySeconds = 50f };

    /// <summary>One Guest from the start and one that comes, drops out and returns, over trees that are found, felled in and out of sight and grow back, a restored match and a lifted fog.</summary>
    [Fact]
    public void EveryGuestHasTheDepositsOfTheHostsViewWheneverItComesAndWhateverHappens()
    {
        (Match match, EntityId worker, EntityId near, _) = Begin();
        SnapshotOutbox host = new();
        SnapshotInbox early = new();
        SnapshotInbox late = new();
        bool isLateHere = false;
        var viewer = Viewer.Of(SideId.Cyan);
        void Check()
        {
            MatchView view = Observer.Observe(match, viewer);
            host.Begin(isLateHere ? [Early, Late] : [Early]);
            Assert.Equal(view with { Fog = null }, early.Read(host.Next(Early, view, [])).View);
            if (isLateHere)
            {
                Assert.Equal(view with { Fog = null }, late.Read(host.Next(Late, view, [])).View);
            }
        }

        void Play(Action act, float seconds = 1f)
        {
            act();
            for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
            {
                TestMatches.RunTicks(match, 1);
                Check();
            }
        }

        Check();
        Play(() => match.ExtractFromDeposit(near, 20));
        SimulationKeyframe before = match.CaptureKeyframe();
        isLateHere = true;
        Play(() => match.ExtractFromDeposit(near, 100), seconds: 7f);
        Play(() => TestOrders.Move(match, [worker], _east), seconds: 8f);
        Assert.Equal(3, Observer.Observe(match, viewer).Deposits.Count);
        isLateHere = false;
        Play(() => TestOrders.Move(match, [worker], _away), seconds: 8f);
        isLateHere = true;
        late = new SnapshotInbox();
        Play(() => TestOrders.Move(match, [worker], _west), seconds: 8f);

        // Back to when it knew fewer of them.
        Play(() => match.RestoreKeyframe(before));
        Assert.Single(Observer.Observe(match, viewer).Deposits);
        viewer = Viewer.Spectator;
        Play(() => { });
        Assert.Equal(3, Observer.Observe(match, viewer).Deposits.Count);
    }

    /// <summary>Of two matches that differ only in what becomes of Deposits out of sight, the Guest is sent the same bytes, when it was there all along and when it joins, until its Team looks again.</summary>
    [Fact]
    public void WhatBecomesOfDepositsOutOfSightChangesNoByte()
    {
        (Match match, EntityId worker, EntityId near, EntityId unfound) = Begin();
        (Match twin, _, _, _) = Begin();
        SnapshotOutbox[] hosts = [new(), new()];
        byte[][] Send(ulong guest) =>
        [
            .. new[] { match, twin }.Select((each, i) =>
            {
                hosts[i].Begin([Early, guest]);
                return hosts[i].Next(guest, Observer.Observe(each, Viewer.Of(SideId.Cyan)), []);
            }),
        ];
        void Both(Action<Match> act)
        {
            act(match);
            act(twin);
        }

        Send(Early);
        Both(each => TestOrders.WalkTo(each, worker, _away));
        Send(Early);

        match.ExtractFromDeposit(near, 100);
        match.ExtractFromDeposit(unfound, 100);
        match.AddDeposit(ShippedGoods.Wood, _east + new Vector3(0f, 0f, 6f), 50);
        for (int tick = 0; tick < 8 * TickRate.TicksPerSecond; tick++)
        {
            // Both grow back meanwhile, small.
            Both(each => TestMatches.RunTicks(each, 1));
            byte[][] sent = Send(Early);
            Assert.Equal(sent[1], sent[0]);
        }

        byte[][] joining = Send(Late);
        Assert.Equal(joining[1], joining[0]);

        Both(each => TestOrders.WalkTo(each, worker, _west));
        byte[][] seen = Send(Early);
        Assert.NotEqual(seen[1], seen[0]);
    }

    [Fact]
    public void AGuestThatMissedASnapshotRefusesTheNextAndGoesOnWithAWholeOne()
    {
        (Match match, _, EntityId near, _) = Begin();
        SnapshotOutbox host = new();
        SnapshotInbox guest = new();
        byte[] Next()
        {
            match.ExtractFromDeposit(near, 5);
            host.Begin([Early]);
            return host.Next(Early, Observer.Observe(match, Viewer.Of(SideId.Cyan)), []);
        }

        guest.Read(Next());
        Next();
        Assert.Throws<InvalidDataException>(() => guest.Read(Next()));

        host.Forget(Early);
        guest.Read(Next());
        Assert.Equal(75, guest.Read(Next()).View.Deposits.Single().Yield);
    }

    /// <summary>Cyan's Worker in the west beside a tree; two more trees stand in the east, where nobody looks. Trees grow back after 5 s.</summary>
    private static (Match Match, EntityId Worker, EntityId Near, EntityId Unfound) Begin()
    {
        MatchDefinitions definitions = TestMatches.Definitions();
        Match match = TestMatches.OnFlatGround(fogOfWar: true, definitions: definitions.With(modes: [TestMatches.ShortCombat with { DepositGrowth = _growth }]));
        EntityId near = match.AddDeposit(ShippedGoods.Wood, _west + new Vector3(3f, 0f, 0f), 100);
        EntityId unfound = match.AddDeposit(ShippedGoods.Wood, _east, 100);
        match.AddDeposit(ShippedGoods.Wood, _east + new Vector3(0f, 0f, -6f), 100);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();
        return (match, worker, near, unfound);
    }
}
