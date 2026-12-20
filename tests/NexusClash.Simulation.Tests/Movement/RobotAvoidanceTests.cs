using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// Robot avoidance resolves in the simulation tick: crossing crowds get past each other without
/// walking through one another, idle Robots step aside for moving ones, which shove through a crowd
/// of them, Robots keep off footprints and terrain walls, and every run of the same crowd ends bit
/// for bit the same, in whatever order the Robots were added.
/// </summary>
public sealed class RobotAvoidanceTests
{
    private const float TickSeconds = 1f / 30f;
    private const int Ticks = 300;
    private const int RobotsPerCrowd = 6;
    private const float Radius = 0.45f;
    private const float Speed = 3f;

    private static RobotAvoidance NewAvoidance() => new(new AvoidanceTuning(4f, 1f, 2f, 0.3f, 0.9f, 10));

    [Fact]
    public void TwoRunsOfACrossingCrowdEndBitForBitIdenticalWhateverTheOrderRobotsWereAdded()
    {
        CrowdRun inOrder = RunCrossingCrowds(reverseInsertion: false);
        CrowdRun again = RunCrossingCrowds(reverseInsertion: false);
        CrowdRun reversed = RunCrossingCrowds(reverseInsertion: true);

        foreach ((EntityId robotId, Vector2 position) in inOrder.Positions)
        {
            Assert.Equal(position, again.Positions[robotId]);
            Assert.Equal(position, reversed.Positions[robotId]);
        }
    }

    [Fact]
    public void CrossingCrowdsReachTheirGoalsWithoutWalkingThroughEachOther()
    {
        CrowdRun run = RunCrossingCrowds(reverseInsertion: false);

        Assert.True(run.ClosestApproach > 0.65f);
        Assert.True(run.WorstGoalMiss < 0.5f);
    }

    [Fact]
    public void AnIdleRobotStepsAsideForAMovingOneWithoutBeingWalkedThrough()
    {
        RobotAvoidance avoidance = NewAvoidance();
        AvoidanceAgent idle = new() { Id = new EntityId(7), Position = Vector2.Zero, Radius = Radius, MaxSpeed = Speed };
        AvoidanceAgent walker = new() { Id = new EntityId(8), Position = new Vector2(-5f, 0.05f), Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        Vector2 goal = new(5f, 0.05f);
        float closest = float.MaxValue;

        for (int tick = 0; tick < Ticks; tick++)
        {
            Vector2 toGoal = goal - walker.Position;
            walker.PreferredVelocity = toGoal.Length() > 0.1f ? LimitLength(toGoal, Speed * TickSeconds) / TickSeconds : Vector2.Zero;
            avoidance.Clear();
            avoidance.Add(walker);
            avoidance.Add(idle);
            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
            idle.Position += idle.Velocity * TickSeconds;
            closest = Math.Min(closest, Vector2.Distance(walker.Position, idle.Position));
        }

        // Both share the avoidance, so the idle Robot gives way by a step, not a stroll (measured 0.83 m).
        Assert.True(idle.Position.Length() < 1f, $"the idle Robot was pushed {idle.Position.Length():0.00} m");
        Assert.True(closest > 0.75f, $"came within {closest:0.00} m");
        Assert.True(Vector2.Distance(walker.Position, goal) < 0.5f);
    }

    [Fact]
    public void AMovingRobotBoxedInByIdleRobotsShovesThroughToItsGoal()
    {
        RobotAvoidance avoidance = NewAvoidance();
        AvoidanceAgent walker = new() { Id = new EntityId(1), Position = Vector2.Zero, Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        List<AvoidanceAgent> idle = new();
        Vector2[] around = [new(0.92f, 0f), new(-0.92f, 0f), new(0f, 0.92f), new(0f, -0.92f), new(1.84f, 0f), new(0.92f, 0.92f), new(0.92f, -0.92f)];
        for (int i = 0; i < around.Length; i++)
        {
            idle.Add(new AvoidanceAgent { Id = new EntityId(10 + i), Position = around[i], Radius = Radius, MaxSpeed = Speed });
        }

        Vector2 goal = new(4f, 0f);

        for (int tick = 0; tick < Ticks; tick++)
        {
            Vector2 toGoal = goal - walker.Position;
            walker.PreferredVelocity = toGoal.Length() > 0.1f ? Vector2.Normalize(toGoal) * Speed : Vector2.Zero;
            avoidance.Clear();
            avoidance.Add(walker);
            foreach (AvoidanceAgent agent in idle)
            {
                avoidance.Add(agent);
            }

            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
            foreach (AvoidanceAgent agent in idle)
            {
                agent.Position += agent.Velocity * TickSeconds;
            }
        }

        Assert.True(Vector2.Distance(walker.Position, goal) < 0.5f);
        foreach (AvoidanceAgent agent in idle)
        {
            Assert.True(Vector2.Distance(agent.Position, walker.Position) > 0.75f);
        }
    }

    [Fact]
    public void ARobotPassingAFootprintKeepsMostOfItsRadiusClearOfIt()
    {
        RobotAvoidance avoidance = NewAvoidance();
        avoidance.SetFootprints([new NavFootprint(Vector3.Zero, new Vector2(4f, 2f))]);
        AvoidanceAgent walker = new() { Id = new EntityId(1), Position = new Vector2(-5f, 1.2f), Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        Vector2 goal = new(5f, 1.2f);
        float closest = float.MaxValue;

        for (int tick = 0; tick < Ticks; tick++)
        {
            Vector2 toGoal = goal - walker.Position;
            walker.PreferredVelocity = toGoal.Length() > 0.1f ? LimitLength(toGoal, Speed * TickSeconds) / TickSeconds : Vector2.Zero;
            avoidance.Clear();
            avoidance.Add(walker);
            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
            closest = Math.Min(closest, DistanceToBox(walker.Position, new Vector2(2f, 1f)));
        }

        // Footprint walls keep 0.3 m less than the radius, so a one-cell gap can be entered (measured 0.20 m).
        Assert.True(closest > Radius - 0.3f, $"came within {closest:0.000} m of the footprint");
        Assert.True(Vector2.Distance(walker.Position, goal) < 0.5f, $"ended at {walker.Position}");
    }

    [Fact]
    public void ARobotHeadingIntoAFootprintJustInsideItsCornerSlipsRoundTheCorner()
    {
        // A path down the footprint's left side, x = -2, as a path at no clearance runs; the Robot has
        // strayed 3 cm the footprint's side of it and so heads squarely into its top face.
        RobotAvoidance avoidance = NewAvoidance();
        avoidance.SetFootprints([new NavFootprint(Vector3.Zero, new Vector2(4f, 2f))]);
        AvoidanceAgent walker = new() { Id = new EntityId(1), Position = new Vector2(-1.97f, 4f), Radius = Radius, MaxSpeed = Speed, IsMoving = true };

        for (int tick = 0; tick < Ticks; tick++)
        {
            walker.PreferredVelocity = new Vector2(0f, -Speed);
            avoidance.Clear();
            avoidance.Add(walker);
            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
        }

        Assert.True(walker.Position.Y < -2f, $"ended at {walker.Position}");
    }

    [Fact]
    public void ARobotHeadingIntoATerrainWallSlidesAlongItWithoutCrossing()
    {
        RobotAvoidance avoidance = NewAvoidance();

        // Walkable ground on the wall's right (X right, Z up): z > 0.
        avoidance.SetTerrainWalls([new NavWall(new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f))]);
        AvoidanceAgent walker = new() { Id = new EntityId(1), Position = new Vector2(0f, 1f), Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        Vector2 aim = new(4f, -2f);
        float lowest = float.MaxValue;

        for (int tick = 0; tick < 60; tick++)
        {
            walker.PreferredVelocity = Vector2.Normalize(aim - walker.Position) * Speed;
            avoidance.Clear();
            avoidance.Add(walker);
            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
            lowest = Math.Min(lowest, walker.Position.Y);
        }

        Assert.True(lowest > -0.01f, $"crossed the wall to z = {lowest:0.000}");
        Assert.True(walker.Position.X > 2f, $"stopped at {walker.Position} instead of sliding along the wall");
    }

    private static float DistanceToBox(Vector2 point, Vector2 halfSize)
    {
        float dx = Math.Max(Math.Abs(point.X) - halfSize.X, 0f);
        float dz = Math.Max(Math.Abs(point.Y) - halfSize.Y, 0f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private sealed record CrowdRun(Dictionary<EntityId, Vector2> Positions, float ClosestApproach, float WorstGoalMiss);

    private static CrowdRun RunCrossingCrowds(bool reverseInsertion)
    {
        List<(AvoidanceAgent Agent, Vector2 Goal)> walkers = new();
        for (int i = 0; i < RobotsPerCrowd; i++)
        {
            float z = (i - (RobotsPerCrowd - 1) * 0.5f) * 1.2f;
            Vector2 west = new(-7f, z);
            Vector2 east = new(7f, z);
            walkers.Add((new AvoidanceAgent { Id = new EntityId(100 + 2 * i), Position = west, Radius = Radius, MaxSpeed = Speed, IsMoving = true }, east));
            walkers.Add((new AvoidanceAgent { Id = new EntityId(101 + 2 * i), Position = east, Radius = Radius, MaxSpeed = Speed, IsMoving = true }, west));
        }

        RobotAvoidance avoidance = NewAvoidance();
        float closest = float.MaxValue;
        for (int tick = 0; tick < Ticks; tick++)
        {
            avoidance.Clear();
            for (int i = 0; i < walkers.Count; i++)
            {
                (AvoidanceAgent agent, Vector2 goal) = walkers[reverseInsertion ? walkers.Count - 1 - i : i];
                Vector2 toGoal = goal - agent.Position;
                agent.PreferredVelocity = toGoal.Length() > 0.1f ? LimitLength(toGoal, Speed * TickSeconds) / TickSeconds : Vector2.Zero;
                avoidance.Add(agent);
            }

            avoidance.Resolve(TickSeconds);
            foreach ((AvoidanceAgent agent, _) in walkers)
            {
                agent.Position += agent.Velocity * TickSeconds;
            }

            closest = Math.Min(closest, ClosestPair(walkers));
        }

        Dictionary<EntityId, Vector2> positions = new();
        float worstMiss = 0f;
        foreach ((AvoidanceAgent agent, Vector2 goal) in walkers)
        {
            positions[agent.Id] = agent.Position;
            worstMiss = Math.Max(worstMiss, Vector2.Distance(agent.Position, goal));
        }

        return new CrowdRun(positions, closest, worstMiss);
    }

    private static float ClosestPair(List<(AvoidanceAgent Agent, Vector2 Goal)> walkers)
    {
        float closest = float.MaxValue;
        for (int i = 0; i < walkers.Count; i++)
        {
            for (int j = i + 1; j < walkers.Count; j++)
            {
                closest = Math.Min(closest, Vector2.Distance(walkers[i].Agent.Position, walkers[j].Agent.Position));
            }
        }

        return closest;
    }

    private static Vector2 LimitLength(Vector2 v, float max)
    {
        float length = v.Length();
        return length > 0f && max < length ? v / length * max : v;
    }
}
