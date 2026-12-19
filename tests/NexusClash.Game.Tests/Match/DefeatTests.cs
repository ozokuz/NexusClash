using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// A Side is Defeated when its HQ is destroyed or it surrenders, and everything it still has is
/// destroyed at once. A Team loses when all its Sides are Defeated; the last Team standing wins.
/// FFA placings follow the order of defeat, and Sides Defeated in the same tick share a placing.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class DefeatTests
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

        _host = new Node3D { Name = "DefeatHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_host);
        var nav = NavSceneRoot.Instantiate();
        _host.AddChild(nav);
        return nav.MatchController;
    }

    private static void DestroyHq(MatchController match, SideId side)
    {
        Building hq = match.GetHq(side)!;
        hq.TakeDamage(hq.CurrentHp);
    }

    private static int LiveRobots(MatchController match, SideId side)
    {
        int count = 0;
        foreach (Robot robot in match.GetRobots(side))
        {
            if (GodotObject.IsInstanceValid(robot) && robot.IsAlive)
            {
                count++;
            }
        }

        return count;
    }

    private static int LiveBuildings(MatchController match, SideId side)
    {
        int count = 0;
        foreach (Building building in match.GetBuildings(side))
        {
            if (GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                count++;
            }
        }

        return count;
    }

    [TestCase]
    public void InTwoVsTwoAnAllySurrenderingIsDefeatedAndTheOtherAllyPlaysOn()
    {
        MatchController match = LoadMatch(MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));
        List<SideId> defeated = new();
        match.SideDefeated += defeated.Add;
        AssertThat(LiveRobots(match, SideId.Orange)).IsGreater(0);

        match.Surrender(SideId.Orange);

        AssertThat(match.IsDefeated(SideId.Orange)).IsTrue();
        AssertThat(match.IsDefeated(SideId.Cyan)).IsFalse();
        AssertThat(defeated).ContainsExactly(SideId.Orange);
        AssertThat(LiveRobots(match, SideId.Orange)).IsEqual(0);
        AssertThat(LiveBuildings(match, SideId.Orange)).IsEqual(0);
        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(match.IsSpectating).IsFalse();
        AssertThat(match.ControlledSide).IsEqual(SideId.Cyan);

        DestroyHq(match, SideId.Lime);
        AssertThat(match.HasMatchEnded).IsFalse();
        DestroyHq(match, SideId.Magenta);

        AssertThat(match.HasMatchEnded).IsTrue();
        AssertThat(match.Result).IsEqual(MatchResult.Victory);
        AssertThat(match.WinningTeam).IsEqual(match.TeamOf(SideId.Cyan));
        AssertThat(match.WinningSides).ContainsExactly(SideId.Cyan, SideId.Orange);
        AssertThat(match.DefeatedSides).ContainsExactly(SideId.Orange, SideId.Lime, SideId.Magenta);
    }

    [TestCase]
    public void ADefeatedSideCannotSurrenderAgainOrBeDefeatedTwice()
    {
        MatchController match = LoadMatch(MatchFormat.TwoVsTwo, MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));
        List<SideId> defeated = new();
        match.SideDefeated += defeated.Add;

        match.Surrender(SideId.Lime);
        match.Surrender(SideId.Lime);

        AssertThat(defeated).ContainsExactly(SideId.Lime);
        AssertThat(match.HasMatchEnded).IsFalse();
    }

    [TestCase]
    public void FreeForAllPlacingsFollowTheOrderOfDefeat()
    {
        MatchController match = LoadMatch(MatchFormat.FreeForAllFour, MatchSeats.DefaultFor(MatchFormat.FreeForAllFour));

        DestroyHq(match, SideId.Orange);
        match.Surrender(SideId.Cyan);
        AssertThat(match.HasMatchEnded).IsFalse();
        DestroyHq(match, SideId.Lime);

        AssertThat(match.HasMatchEnded).IsTrue();
        AssertThat(match.Result).IsEqual(MatchResult.Defeat);
        AssertThat(match.WinningSides).ContainsExactly(SideId.Magenta);
        IReadOnlyList<IReadOnlyList<SideId>> placings = match.Placings;
        AssertThat(placings.Count).IsEqual(4);
        AssertThat(placings[0]).ContainsExactly(SideId.Magenta);
        AssertThat(placings[1]).ContainsExactly(SideId.Lime);
        AssertThat(placings[2]).ContainsExactly(SideId.Cyan);
        AssertThat(placings[3]).ContainsExactly(SideId.Orange);
    }

    /// <summary>A Worker of <paramref name="side"/> standing at <paramref name="target"/>'s edge, ordered to strike it.</summary>
    private static Robot SendWorkerToStrike(MatchController match, SideId side, Building target)
    {
        Robot worker = match.GetRobots(side)[0];
        Vector3 outward = (Vector3.Zero - target.GlobalPosition) with { Y = 0f };
        Vector3 edge = target.GetClosestEdgePoint(target.GlobalPosition + outward.Normalized() * 20f);
        worker.GlobalPosition = match.OnGround(edge + outward.Normalized() * 0.8f);
        return worker;
    }

    [TestCase]
    public void HqsDestroyedInTheSameTickDefeatBothSidesTogetherAndTheMatchIsADraw()
    {
        MatchController match = LoadMatch(MatchFormat.OneVsOne, MatchSeats.HostVsBot);
        match.SetBotEnabled(false);
        Building cyanHq = match.GetHq(SideId.Cyan)!;
        Building orangeHq = match.GetHq(SideId.Orange)!;
        Robot cyanWorker = SendWorkerToStrike(match, SideId.Cyan, orangeHq);
        Robot orangeWorker = SendWorkerToStrike(match, SideId.Orange, cyanHq);
        match.RunTicks(1);
        AssertThat(RobotCommandService.IssueAttackOrder(cyanWorker, orangeHq, match).AllAccepted).IsTrue();
        AssertThat(RobotCommandService.IssueAttackOrder(orangeWorker, cyanHq, match).AllAccepted).IsTrue();
        cyanHq.TakeDamage(cyanHq.CurrentHp - 1);
        orangeHq.TakeDamage(orangeHq.CurrentHp - 1);

        for (int i = 0; i < 600 && !match.HasMatchEnded; i++)
        {
            match.RunTicks(1);
        }

        AssertThat(cyanHq.IsAlive).IsFalse();
        AssertThat(orangeHq.IsAlive).IsFalse();
        AssertThat(match.Result).IsEqual(MatchResult.Draw);
        AssertThat(match.WinningTeam).IsNull();
        AssertThat(match.WinningSides).IsEmpty();
        AssertThat(match.Placings.Count).IsEqual(1);
        AssertThat(match.Placings[0]).ContainsExactly(SideId.Cyan, SideId.Orange);
    }

    [TestCase]
    public void InFreeForAllSidesWhoseHqsFallInTheSameTickShareAPlacing()
    {
        MatchController match = LoadMatch(MatchFormat.FreeForAllThree, MatchSeats.DefaultFor(MatchFormat.FreeForAllThree));
        match.SetBotEnabled(false);
        Building cyanHq = match.GetHq(SideId.Cyan)!;
        Building orangeHq = match.GetHq(SideId.Orange)!;
        Robot limeAtCyan = SendWorkerToStrike(match, SideId.Lime, cyanHq);
        Robot limeAtOrange = match.GetRobots(SideId.Lime)[1];
        Vector3 outward = (Vector3.Zero - orangeHq.GlobalPosition) with { Y = 0f };
        limeAtOrange.GlobalPosition = match.OnGround(
            orangeHq.GetClosestEdgePoint(orangeHq.GlobalPosition + outward.Normalized() * 20f) + outward.Normalized() * 0.8f);
        match.RunTicks(1);
        AssertThat(RobotCommandService.IssueAttackOrder(limeAtCyan, cyanHq, match).AllAccepted).IsTrue();
        AssertThat(RobotCommandService.IssueAttackOrder(limeAtOrange, orangeHq, match).AllAccepted).IsTrue();
        cyanHq.TakeDamage(cyanHq.CurrentHp - 1);
        orangeHq.TakeDamage(orangeHq.CurrentHp - 1);

        for (int i = 0; i < 600 && !match.HasMatchEnded; i++)
        {
            match.RunTicks(1);
        }

        AssertThat(match.Result).IsEqual(MatchResult.Defeat);
        AssertThat(match.WinningSides).ContainsExactly(SideId.Lime);
        AssertThat(match.Placings.Count).IsEqual(2);
        AssertThat(match.Placings[0]).ContainsExactly(SideId.Lime);
        AssertThat(match.Placings[1]).ContainsExactly(SideId.Cyan, SideId.Orange);
    }
}
