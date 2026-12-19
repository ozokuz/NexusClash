using NexusClash.Simulation.Robots;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using static GdUnit4.Assertions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Match;

/// <summary>
/// Matches with more than two Sides, loaded from Match setup the way the title screen loads them:
/// every Side gets its own HQ and opening Workers and a Bot plays every Bot Seat. Which Sides are
/// allies is a simulation rule (MatchFormatsTests).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TeamMatchTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        if (_host != null && GodotObject.IsInstanceValid(_host))
        {
            _host.GetParent()?.RemoveChild(_host);
            _host.Free();
        }
        _host = null;
    }

    private MatchController LoadMatch(MatchFormat format, MatchSeats seats)
    {
        SceneRoutes.SceneChanger = _ => { };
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
        HashSet<int> hqIds = new();
        List<Vector3> hqPositions = new();
        foreach (SideId side in match.Sides)
        {
            Building? hq = match.GetHq(side);
            AssertThat(hq).IsNotNull();
            AssertThat(hq!.Side).IsEqual(side);
            AssertThat(hq.IsAlive).IsTrue();
            AssertThat(hqIds.Add(hq.Id.Value)).IsTrue();
            foreach (Vector3 other in hqPositions)
            {
                AssertThat(hq.GlobalPosition.DistanceTo(other)).IsGreater(10f);
            }

            hqPositions.Add(hq.GlobalPosition);

            List<RobotState> robots = TestRobots.Of(match, side);
            AssertThat(robots.Count).IsGreater(0);
            AssertThat(DefinitionIds.RobotTypeOf(robots[0].Definition)).IsEqual(RobotType.Worker);
        }

        AssertThat(match.BotFor(SideId.Cyan)).IsNull();
        foreach (SideId side in new[] { SideId.Orange, SideId.Lime, SideId.Magenta })
        {
            MatchBot? bot = match.BotFor(side);
            AssertThat(bot).IsNotNull();
            AssertThat(bot!.Enabled).IsTrue();
            AssertThat(bot.Side).IsEqual(side);
        }
    }
}
