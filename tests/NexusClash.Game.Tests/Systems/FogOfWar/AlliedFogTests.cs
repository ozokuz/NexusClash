using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.FogOfWar;

/// <summary>
/// Allied Fog of war in 2v2: Current sight and Exploration are shared per Team, so what an ally
/// sees the whole Team sees, and what an ally discovered stays known to the whole Team.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class AlliedFogTests
{
    [TestCase]
    public async Task AnAllysSightIsSharedByTheWholeTeam()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlliedFogScene" });
        ArenaBuildResult arena = await BuildTwoVsTwoAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            FogOfWarSystem fog = arena.FogOfWar;
            Vector3 spot = FarFromEveryHq(match);
            Robot lime = match.SpawnRobot(SideId.Lime, RobotType.Worker, spot);
            Building limeStation = ArenaBuilder.CreateBuildingNode(
                "LimeStation", spot + new Vector3(0f, 0f, 4f), SideId.Lime, BuildingType.OreStation, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
            match.RegisterBuilding(limeStation);
            fog.RefreshVisibility();

            // Nobody on Cyan's Team is near yet.
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, lime)).IsFalse();
            AssertThat(fog.GetPlayerVisibilityAt(spot)).IsEqual(VisibilityState.Unexplored);

            Robot orangeScout = match.SpawnRobot(SideId.Orange, RobotType.Worker, spot + new Vector3(-3f, 0f, 0f));
            fog.RefreshVisibility();

            AssertThat(orangeScout.IsVisibleToPlayer).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, lime)).IsTrue();
            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, lime)).IsTrue();
            AssertThat(lime.IsVisibleToPlayer).IsTrue();
            AssertThat(fog.GetPlayerVisibilityAt(spot)).IsEqual(VisibilityState.Visible);

            // The other Team shares its own sight the same way: Magenta sees what Lime sees.
            AssertThat(fog.IsEntityVisibleTo(SideId.Magenta, orangeScout)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Lime, orangeScout)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task WhatAnAllyExploredAndDiscoveredStaysKnownToTheTeam()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlliedExplorationScene" });
        ArenaBuildResult arena = await BuildTwoVsTwoAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            FogOfWarSystem fog = arena.FogOfWar;
            Vector3 spot = FarFromEveryHq(match);
            Building limeStation = ArenaBuilder.CreateBuildingNode(
                "LimeStation", spot, SideId.Lime, BuildingType.OreStation, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
            match.RegisterBuilding(limeStation);
            fog.RefreshVisibility();
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Cyan, limeStation)).IsFalse();

            Robot orangeScout = match.SpawnRobot(SideId.Orange, RobotType.Worker, spot + new Vector3(-4f, 0f, 0f));
            fog.RefreshVisibility();
            orangeScout.TakeDamage(orangeScout.CurrentHp);
            fog.RefreshVisibility();

            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, limeStation)).IsFalse();
            AssertThat(fog.GetPlayerVisibilityAt(spot)).IsEqual(VisibilityState.Explored);
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Cyan, limeStation)).IsTrue();
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Orange, limeStation)).IsTrue();
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Magenta, limeStation)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    private static async Task<ArenaBuildResult> BuildTwoVsTwoAsync(ISceneRunner runner)
    {
        var config = MatchConfig.LoadDefault();
        config.Format = MatchFormat.TwoVsTwo;
        config.Seats = MatchSeats.DefaultFor(MatchFormat.TwoVsTwo);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config);
        arena.MatchController.SetBotEnabled(false);
        arena.MatchController.InitializeMatch();
        return arena;
    }

    /// <summary>Open ground at least 30 m from every HQ, so no opening Worker or HQ sees it.</summary>
    private static Vector3 FarFromEveryHq(MatchController match)
    {
        Vector2 half = (match.Map!.Size * 0.5f).ToGodot();
        for (float x = -half.X; x <= half.X; x += 4f)
        {
            for (float z = -half.Y; z <= half.Y; z += 4f)
            {
                Vector3 candidate = new(x, 0f, z);
                if (!IsFarFromEveryHq(match, candidate, 34f))
                {
                    continue;
                }

                Vector3 open = OpenGround.Near(match, candidate, 6f);
                if (IsFarFromEveryHq(match, open, 30f))
                {
                    return open;
                }
            }
        }

        throw new System.InvalidOperationException("No open ground 30 m from every HQ.");
    }

    private static bool IsFarFromEveryHq(MatchController match, Vector3 point, float distance)
    {
        foreach (SideId side in match.Sides)
        {
            Vector3 hq = match.GetHq(side)!.GlobalPosition;
            if (new Vector2(hq.X - point.X, hq.Z - point.Z).Length() <= distance)
            {
                return false;
            }
        }

        return true;
    }
}
