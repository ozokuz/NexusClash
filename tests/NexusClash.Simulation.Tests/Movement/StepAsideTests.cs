using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// An Idle Robot steps aside when a teammate needs the space (#53), but never for enemies: a
/// group gets through a one-cell gap that teammates stand Idle in, while an Idle Robot holding the
/// gap against enemies stays in it.
/// </summary>
public sealed class StepAsideTests
{
    [Theory]
    [InlineData(-4f)]
    [InlineData(-2f)]
    [InlineData(0f)]
    public void AGroupGetsThroughAOneCellGapWithTeammatesStandingIdleInIt(float startZ)
    {
        Match match = GapLayouts.WithAOneCellGap();
        EntityId[] standing = [Spawn(match, SideId.Cyan, new Vector3(-1f, 0f, 0.5f)), Spawn(match, SideId.Cyan, new Vector3(1f, 0f, 0.5f))];
        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, startZ), 12);
        Assert.All(standing, id => Assert.True(match.IsRobotIdle(id)));

        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);
        bool arrived = TestMatches.RunUntil(match, () => group.All(id => !match.GetRobot(id).Mover.IsMoving), 20f);

        Assert.True(arrived, $"after 20 s, {group.Count(id => match.GetRobot(id).Mover.IsMoving)} of {group.Count} Robots were still on the way");
        Assert.All(group, id => Assert.True(match.GetRobot(id).Position.X > 2f, $"Robot {id.Value} stopped at {match.GetRobot(id).Position}, short of the gap's far end"));
    }

    [Theory]
    [InlineData(-4f)]
    [InlineData(-2f)]
    [InlineData(0f)]
    public void AnIdleRobotInAGapStaysThereWhenEnemiesPushAgainstIt(float startZ)
    {
        Match match = GapLayouts.WithAOneCellGap();
        EntityId holder = Spawn(match, SideId.Cyan, new Vector3(0f, 0f, 0.5f));
        List<EntityId> enemies = [];
        for (int i = 0; i < 8; i++)
        {
            enemies.Add(Spawn(match, SideId.Orange, new Vector3(-8f - (i % 4 * 1.2f), 0f, startZ + (i / 4 * 1.2f))));
        }

        Assert.Equal(enemies.Count, TestOrders.Move(match, [.. enemies], new Vector3(8f, 0f, 0f)).Accepted);
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);

        Vector3 at = match.GetRobot(holder).Position;
        Assert.True(at.X is > -2f and < 2f && at.Z is > 0f and < 1f, $"the Idle Robot was pushed out of the gap to {at}");
    }

    [Fact]
    public void AnIdleRobotStaysWhenATouchingTeammateMovesAway()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId idle = Spawn(match, SideId.Cyan, Vector3.Zero);
        EntityId leaving = Spawn(match, SideId.Cyan, new Vector3(0.52f, 0f, 0f));

        Assert.True(TestOrders.Move(match, [leaving], new Vector3(10f, 0f, 0f)).Succeeded);
        bool steppedAside = false;
        for (int tick = 0; tick < TickRate.TicksPerSecond; tick++)
        {
            TestMatches.RunTicks(match, 1);
            steppedAside |= match.GetRobot(idle).Mover.IsSteppingAside;
        }

        Assert.False(steppedAside, "the Idle Robot stepped aside for a teammate moving away from it");
    }

    /// <summary>Spawns an unarmed Combat robot, so Robots of the two Sides walk past each other without fighting.</summary>
    private static EntityId Spawn(Match match, SideId side, Vector3 at)
    {
        EntityId id = match.SpawnRobot(side, TestMatches.CombatRobot, at);
        match.SetAmmo(id, 0);
        return id;
    }
}
