using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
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
/// A Guest draws each Robot between the last two snapshots it received, by their ticks, and draws
/// one the Host teleported in its new place at once.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class GuestInterpolationTests
{
    private const int RobotId = 500;

    private static MatchSnapshot Snapshot(long tick, Vector3 at, long teleportedAtTick = 0)
    {
        RobotView robot = TestViews.Robot(RobotId, SideId.Orange, RobotType.Worker, at) with { TeleportedAtTick = teleportedAtTick };
        var view = new MatchView(tick, 0, Viewer.Of(SideId.Orange), [], [robot], [], [], null, MatchOutcome.Ongoing);
        return new MatchSnapshot(view, []);
    }

    private static void AssertDrawnAt(Robot robot, Vector3 expected)
    {
        Vector3 drawn = robot.GlobalPosition;
        AssertThat(new Vector2(drawn.X - expected.X, drawn.Z - expected.Z).Length()).IsLess(0.01f);
    }

    [TestCase]
    public void RobotsMoveBetweenTheLastTwoSnapshotsAndATeleportedOneJumps()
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
            AssertThat(guest.TryGetRobot(new EntityId(RobotId), out Robot? robot)).IsTrue();

            // It starts from the snapshot before, wherever it was drawn when the new one came.
            guest.InterpolateGuestViews(0f);
            AssertDrawnAt(robot!, b);
            guest.InterpolateGuestViews(tick * 0.5f);
            AssertDrawnAt(robot!, b.Lerp(c, 0.5f));

            // Two ticks apart, it takes two ticks to get there.
            Vector3 d = c + new Vector3(1f, 0f, 0f);
            guest.ShowGuestSnapshot(Snapshot(14, d));
            guest.InterpolateGuestViews(tick);
            AssertDrawnAt(robot!, c.Lerp(d, 0.5f));

            // Teleported since the last snapshot, it is drawn in its new place at once.
            Vector3 e = d + new Vector3(0f, 0f, 1f);
            guest.ShowGuestSnapshot(Snapshot(15, e, teleportedAtTick: 15));
            guest.InterpolateGuestViews(0f);
            AssertDrawnAt(robot!, e);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
