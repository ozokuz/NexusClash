using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Movement;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Movement;

/// <summary>
/// Robot avoidance resolves in the simulation tick: crossing crowds get past each other without
/// walking through one another, moving Robots go around idle ones and shove through a crowd of them, and every run of the same crowd
/// ends bit for bit the same, in whatever order the Robots were added.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RobotAvoidanceTests
{
    private const float TickSeconds = 1f / 30f;
    private const int Ticks = 300;
    private const int RobotsPerCrowd = 6;
    private const float Radius = 0.45f;
    private const float Speed = 3f;

    private static RobotAvoidance NewAvoidance() => new(MatchConfig.LoadDefault().Avoidance);

    [TestCase]
    public void TwoRunsOfACrossingCrowdEndBitForBitIdenticalWhateverTheOrderRobotsWereAdded()
    {
        CrowdRun inOrder = RunCrossingCrowds(reverseInsertion: false);
        CrowdRun again = RunCrossingCrowds(reverseInsertion: false);
        CrowdRun reversed = RunCrossingCrowds(reverseInsertion: true);

        foreach ((int netId, Vector2 position) in inOrder.Positions)
        {
            AssertThat(again.Positions[netId] == position).IsTrue();
            AssertThat(reversed.Positions[netId] == position).IsTrue();
        }
    }

    [TestCase]
    public void CrossingCrowdsReachTheirGoalsWithoutWalkingThroughEachOther()
    {
        CrowdRun run = RunCrossingCrowds(reverseInsertion: false);

        AssertThat(run.ClosestApproach).IsGreater(0.65f);
        AssertThat(run.WorstGoalMiss).IsLess(0.5f);
    }

    [TestCase]
    public void AMovingRobotGoesAroundAnIdleOneWhichBarelyMoves()
    {
        RobotAvoidance avoidance = NewAvoidance();
        AvoidanceAgent idle = new() { NetId = 7, Position = Vector2.Zero, Radius = Radius, MaxSpeed = Speed };
        AvoidanceAgent walker = new() { NetId = 8, Position = new Vector2(-5f, 0.05f), Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        Vector2 goal = new(5f, 0.05f);
        float closest = float.MaxValue;

        for (int tick = 0; tick < Ticks; tick++)
        {
            Vector2 toGoal = goal - walker.Position;
            walker.PreferredVelocity = toGoal.Length() > 0.1f ? toGoal.LimitLength(Speed * TickSeconds) / TickSeconds : Vector2.Zero;
            avoidance.Clear();
            avoidance.Add(walker);
            avoidance.Add(idle);
            avoidance.Resolve(TickSeconds);
            walker.Position += walker.Velocity * TickSeconds;
            idle.Position += idle.Velocity * TickSeconds;
            closest = Math.Min(closest, walker.Position.DistanceTo(idle.Position));
        }

        AssertThat(idle.Position.Length()).IsLess(0.15f);
        AssertThat(closest).IsGreater(0.75f);
        AssertThat(walker.Position.DistanceTo(goal)).IsLess(0.5f);
    }

    [TestCase]
    public void AMovingRobotBoxedInByIdleRobotsShovesThroughToItsGoal()
    {
        RobotAvoidance avoidance = NewAvoidance();
        AvoidanceAgent walker = new() { NetId = 1, Position = Vector2.Zero, Radius = Radius, MaxSpeed = Speed, IsMoving = true };
        List<AvoidanceAgent> idle = new();
        Vector2[] around = [new(0.92f, 0f), new(-0.92f, 0f), new(0f, 0.92f), new(0f, -0.92f), new(1.84f, 0f), new(0.92f, 0.92f), new(0.92f, -0.92f)];
        for (int i = 0; i < around.Length; i++)
        {
            idle.Add(new AvoidanceAgent { NetId = 10 + i, Position = around[i], Radius = Radius, MaxSpeed = Speed });
        }

        Vector2 goal = new(4f, 0f);

        for (int tick = 0; tick < Ticks; tick++)
        {
            Vector2 toGoal = goal - walker.Position;
            walker.PreferredVelocity = toGoal.Length() > 0.1f ? toGoal.Normalized() * Speed : Vector2.Zero;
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

        AssertThat(walker.Position.DistanceTo(goal)).IsLess(0.5f);
        foreach (AvoidanceAgent agent in idle)
        {
            AssertThat(agent.Position.DistanceTo(walker.Position)).IsGreater(0.75f);
        }
    }

    private sealed record CrowdRun(Dictionary<int, Vector2> Positions, float ClosestApproach, float WorstGoalMiss);

    private static CrowdRun RunCrossingCrowds(bool reverseInsertion)
    {
        List<(AvoidanceAgent Agent, Vector2 Goal)> walkers = new();
        for (int i = 0; i < RobotsPerCrowd; i++)
        {
            float z = (i - (RobotsPerCrowd - 1) * 0.5f) * 1.2f;
            Vector2 west = new(-7f, z);
            Vector2 east = new(7f, z);
            walkers.Add((new AvoidanceAgent { NetId = 100 + 2 * i, Position = west, Radius = Radius, MaxSpeed = Speed, IsMoving = true }, east));
            walkers.Add((new AvoidanceAgent { NetId = 101 + 2 * i, Position = east, Radius = Radius, MaxSpeed = Speed, IsMoving = true }, west));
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
                agent.PreferredVelocity = toGoal.Length() > 0.1f ? toGoal.LimitLength(Speed * TickSeconds) / TickSeconds : Vector2.Zero;
                avoidance.Add(agent);
            }

            avoidance.Resolve(TickSeconds);
            foreach ((AvoidanceAgent agent, _) in walkers)
            {
                agent.Position += agent.Velocity * TickSeconds;
            }

            closest = Math.Min(closest, ClosestPair(walkers));
        }

        Dictionary<int, Vector2> positions = new();
        float worstMiss = 0f;
        foreach ((AvoidanceAgent agent, Vector2 goal) in walkers)
        {
            positions[agent.NetId] = agent.Position;
            worstMiss = Math.Max(worstMiss, agent.Position.DistanceTo(goal));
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
                closest = Math.Min(closest, walkers[i].Agent.Position.DistanceTo(walkers[j].Agent.Position));
            }
        }

        return closest;
    }
}
