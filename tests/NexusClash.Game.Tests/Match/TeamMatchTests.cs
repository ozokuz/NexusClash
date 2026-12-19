using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Bot;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Matches with more than two Sides, loaded from Match setup the way the title screen loads them:
/// every Side gets its own HQ, Stockpile and opening Workers, a Bot plays every Bot Seat, and
/// allies are told apart from enemies by Team.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TeamMatchTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
        if (_host != null && GodotObject.IsInstanceValid(_host))
        {
            _host.GetParent()?.RemoveChild(_host);
            _host.Free();
        }
        _host = null;
    }

    private MatchController LoadMatch(MatchFormat format, MatchSeats seats)
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { Format = format, Seats = seats });

        _host = new Node3D { Name = "TeamMatchHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_host);
        var nav = NavSceneRoot.Instantiate();
        _host.AddChild(nav);
        return nav.MatchController;
    }

    [TestCase]
    public void ATwoVsTwoMatchGivesEachOfTheFourSidesAnHqWorkersAndABotWhereABotSits()
    {
        MatchController match = LoadMatch(MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));

        AssertThat(match.Sides).ContainsExactly(SideId.Cyan, SideId.Orange, SideId.Lime, SideId.Magenta);
        HashSet<int> hqNetIds = new();
        List<Vector3> hqPositions = new();
        foreach (SideId side in match.Sides)
        {
            Building? hq = match.GetHq(side);
            AssertThat(hq).IsNotNull();
            AssertThat(hq!.Side).IsEqual(side);
            AssertThat(hq.IsAlive).IsTrue();
            AssertThat(hqNetIds.Add(hq.NetId)).IsTrue();
            foreach (Vector3 other in hqPositions)
            {
                AssertThat(hq.GlobalPosition.DistanceTo(other)).IsGreater(10f);
            }

            hqPositions.Add(hq.GlobalPosition);

            AssertThat(match.GetRobots(side).Count).IsGreater(0);
            AssertThat(match.GetRobots(side)[0].Type).IsEqual(RobotType.Worker);
        }

        AssertThat(match.BotFor(SideId.Cyan)).IsNull();
        foreach (SideId side in new[] { SideId.Orange, SideId.Lime, SideId.Magenta })
        {
            BotController? bot = match.BotFor(side);
            AssertThat(bot).IsNotNull();
            AssertThat(bot!.BotEnabled).IsTrue();
            AssertThat(bot.ControlledSide).IsEqual(side);
        }
    }

    [TestCase]
    public void AlliesAreTheSidesOnTheSameTeam()
    {
        MatchController match = LoadMatch(MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));

        AssertThat(match.AreAllies(SideId.Cyan, SideId.Orange)).IsTrue();
        AssertThat(match.AreAllies(SideId.Cyan, SideId.Lime)).IsFalse();
        AssertThat(match.EnemiesOf(SideId.Magenta)).ContainsExactly(SideId.Cyan, SideId.Orange);
    }
}
