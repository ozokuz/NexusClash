using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// A Guest gives the Host at most <see cref="LanMatchSync.MaxGuestOrdersPerTick"/> orders a tick: the
/// rest are refused at once with an outcome and never reach the match, and the next tick takes more.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanOrderCapTests
{
    [TestCase]
    public void AGuestsOrdersBeyondTheCapInOneTickAreRefusedAndNeverQueued()
    {
        Node3D? hostRoot = null;
        LanSession? orangeGuest = null;
        List<OrderOutcome> outcomes = new();
        void Heard(ulong _, PacketReader reader) => outcomes.Add(OrderOutcomeCodec.Read(reader));
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.SimulationSpeed = 0f;
            LanMatchSync hostSync = hostMatch.LanSync!;
            orangeGuest = LanTestHelper.Partners[0];
            orangeGuest.OrderOutcomeReceived += Heard;
            int cap = LanMatchSync.MaxGuestOrdersPerTick;
            const int excess = 5;
            int pendingBefore = hostMatch.Simulation!.PendingOrders.Count;

            for (int i = 0; i < cap + excess; i++)
            {
                LanTestHelper.SendOrder(orangeGuest, MatchOrder.SetAutoRearm(SideId.Orange, [], true), (uint)(i + 1));
            }

            AssertThat(LanTestHelper.PumpLoopback(() => outcomes.Count == excess)).IsTrue();
            AssertThat(hostMatch.Simulation.PendingOrders.Count - pendingBefore).IsEqual(cap);
            foreach (OrderOutcome outcome in outcomes)
            {
                AssertThat(outcome.Rejection).IsEqual(OrderRejection.InvalidOrder);
                AssertThat(outcome.Tag.Value).IsGreater((uint)cap);
            }

            // Once the tick ran, the Guest may give orders again.
            hostMatch.RunTicks(1);
            outcomes.Clear();
            LanTestHelper.SendOrder(orangeGuest, MatchOrder.SetAutoRearm(SideId.Orange, [], true), 100);
            AssertThat(LanTestHelper.PumpLoopback(() => hostMatch.Simulation.PendingOrders.Count == 1)).IsTrue();
        }
        finally
        {
            if (orangeGuest != null)
            {
                orangeGuest.OrderOutcomeReceived -= Heard;
            }

            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }
}
