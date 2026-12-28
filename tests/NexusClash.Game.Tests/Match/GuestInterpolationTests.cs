using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// A Guest draws each Unit between the last two snapshots it received, by their ticks, and after
/// the Host restored the match (a new view epoch) draws it in its new place at once.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class GuestInterpolationTests
{
    private const int UnitId = 500;

    private static MatchSnapshot Snapshot(long tick, Vector3 at, int epoch = 0)
    {
        UnitView unit = TestViews.Unit(UnitId, SideId.Orange, UnitIds.Worker, at);
        var view = new MatchView(tick, epoch, Viewer.Of(SideId.Orange), [], [unit], [], [], null, MatchOutcome.Ongoing);
        return new MatchSnapshot(view, []);
    }

    private static void AssertDrawnAt(Unit unit, Vector3 expected)
    {
        Vector3 drawn = unit.GlobalPosition;
        AssertThat(new Vector2(drawn.X - expected.X, drawn.Z - expected.Z).Length()).IsLess(0.01f);
    }

    [TestCase]
    public void UnitsMoveBetweenTheLastTwoSnapshotsAndJumpAfterARestore()
    {
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guest = guestNav.Arena!.MatchController;
            Vector3 a = OpenGround.Near(guest, guest.OrangeHq!.GlobalPosition + new Vector3(6f, 0f, 6f), 8f);
            Vector3 b = a + new Vector3(0.5f, 0f, 0f);
            Vector3 c = b + new Vector3(0.5f, 0f, 0f);
            float tick = TickRate.TickSeconds;

            guest.ShowGuestSnapshot(Snapshot(10, a));
            guest.ShowGuestSnapshot(Snapshot(11, b));
            guest.ShowGuestSnapshot(Snapshot(12, c));
            AssertThat(guest.TryGetUnit(new EntityId(UnitId), out Unit? unit)).IsTrue();

            // It starts from the snapshot before, wherever it was drawn when the new one came.
            guest.InterpolateGuestViews(0f);
            AssertDrawnAt(unit!, b);
            guest.InterpolateGuestViews(tick * 0.5f);
            AssertDrawnAt(unit!, b.Lerp(c, 0.5f));

            // Two ticks apart, it takes two ticks to get there.
            Vector3 d = c + new Vector3(1f, 0f, 0f);
            guest.ShowGuestSnapshot(Snapshot(14, d));
            guest.InterpolateGuestViews(tick);
            AssertDrawnAt(unit!, c.Lerp(d, 0.5f));

            // After a restore it is drawn in its new place at once.
            Vector3 e = d + new Vector3(0f, 0f, 1f);
            guest.ShowGuestSnapshot(Snapshot(15, e, epoch: 1));
            guest.InterpolateGuestViews(0f);
            AssertDrawnAt(unit!, e);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    public void AfterARestoreOnlyTheDepositsOfItsViewAreLeft()
    {
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guest = guestNav.Arena!.MatchController;
            DepositView kept = TestViews.Deposit(600, ShippedGoods.Wood, new Vector3(8f, 0f, 8f), 50, 50);
            DepositView gone = TestViews.Deposit(601, ShippedGoods.Wood, new Vector3(12f, 0f, 8f), 50, 50);
            DepositView other = TestViews.Deposit(601, ShippedGoods.Ore, new Vector3(-8f, 0f, 8f), 50, 50);
            void Show(long tick, int epoch, params DepositView[] deposits) =>
                guest.ShowGuestSnapshot(new MatchSnapshot(new MatchView(tick, epoch, Viewer.Of(SideId.Orange), [], [], [], [.. deposits], null, MatchOutcome.Ongoing), []));

            Show(10, 0, kept, gone);
            AssertThat(guest.Deposits.Count).IsEqual(2);
            Show(4, 1, kept);
            AssertThat(guest.Deposits.Count).IsEqual(1);
            AssertThat(guest.TryGetDeposit(gone.Id, out _)).IsFalse();

            // The restored match may give the id to another one.
            Show(5, 1, kept, gone);
            Show(3, 2, kept, other);
            AssertThat(guest.TryGetDeposit(other.Id, out Deposit? drawn)).IsTrue();
            AssertThat(drawn!.Good).IsEqual(ShippedGoods.Ore);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
