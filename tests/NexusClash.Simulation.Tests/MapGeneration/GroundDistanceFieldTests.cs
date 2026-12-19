using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Ground paths follow the navmesh a 0.5 m-radius Robot walks on: a corridor one cell wide is
/// closed, Deposits and buildings block what they stand on plus the Robot's radius, and a target
/// counts as reached once a Robot can stand within reach of its edge.
/// </summary>
public sealed class GroundDistanceFieldTests
{
    /// <summary>Two 8 × 8 rooms joined by a corridor <paramref name="corridorWidth"/> cells wide and 6 long.</summary>
    private static MapTerrain TwoRooms(int corridorWidth, out int left, out int right)
    {
        var terrain = MapTerrain.CreateFlat(22, 8);
        int top = 4 - corridorWidth / 2;
        for (int z = 0; z < 8; z++)
        {
            for (int x = 8; x < 14; x++)
            {
                bool corridor = z >= top && z < top + corridorWidth;
                terrain.SetBlocked(terrain.Index(x, z), !corridor);
            }
        }

        left = terrain.Index(3, 4);
        right = terrain.Index(18, 4);
        return terrain;
    }

    [Fact]
    public void ACorridorOneCellWideIsClosedToARobot()
    {
        MapTerrain terrain = TwoRooms(1, out int left, out int right);

        var field = GroundDistanceField.From(terrain, left);

        Assert.False(field.IsReachable(right));
        Assert.True(field.IsReachable(terrain.Index(5, 4)));
    }

    [Fact]
    public void ACorridorTwoCellsWideIsOpen()
    {
        MapTerrain terrain = TwoRooms(2, out int left, out int right);

        var field = GroundDistanceField.From(terrain, left);

        Assert.True(field.IsReachable(right));
        Assert.InRange(field.MetersAt(right), 15f, 17f);
    }

    [Fact]
    public void ADepositInACorridorClosesIt()
    {
        MapTerrain terrain = TwoRooms(3, out int left, out int right);
        Vector3 corridorMiddle = terrain.CellCenter(11, 4);
        var deposit = new GroundRect(corridorMiddle.X - 0.65f, corridorMiddle.Z - 0.65f, new Vector2(1.3f, 1.3f));

        var open = GroundDistanceField.From(terrain, left);
        var blocked = GroundDistanceField.From(terrain, left, new[] { deposit });

        Assert.True(open.IsReachable(right));
        Assert.False(blocked.IsReachable(right));
    }

    [Fact]
    public void ASourceInsideAFootprintStartsFromTheNearestGroundARobotCanStandOn()
    {
        var terrain = MapTerrain.CreateFlat(20, 20);
        int hqCell = terrain.Index(10, 10);
        Vector3 hq = terrain.CellCenter(hqCell);
        var hqFootprint = new GroundRect(hq.X - 2f, hq.Z - 2f, new Vector2(4f, 4f));

        var field = GroundDistanceField.From(terrain, hqCell, new[] { hqFootprint });

        Assert.False(field.IsReachable(hqCell));
        Assert.True(field.IsReachable(terrain.Index(2, 2)));
    }

    [Fact]
    public void ATargetIsApproachedFromWithinReachOfItsEdge()
    {
        var terrain = MapTerrain.CreateFlat(30, 10);
        int source = terrain.Index(2, 5);
        Vector3 target = terrain.CellCenter(20, 5);
        Vector2 footprint = new(1.3f, 1.3f);
        var solid = new GroundRect(target.X - 0.65f, target.Z - 0.65f, new Vector2(1.3f, 1.3f));

        var field = GroundDistanceField.From(terrain, source, new[] { solid });

        // 18 m between the centres, less the half footprint and the 1.25 m reach.
        Assert.InRange(field.ApproachMeters(target, footprint, 1.25f), 15.5f, 17f);
        Assert.False(field.IsReachable(terrain.Index(20, 5)));
    }

    [Fact]
    public void AFenceOfDepositsCanStillBeApproachedFromTheNearSide()
    {
        // A row of Deposits across the whole room: the far side is cut off, but each Deposit is
        // still within reach from the near side.
        var terrain = MapTerrain.CreateFlat(20, 20);
        int source = terrain.Index(10, 2);
        var fence = new GroundRect[10];
        for (int i = 0; i < fence.Length; i++)
        {
            Vector3 centre = terrain.CellCenter(i * 2, 10);
            fence[i] = new GroundRect(centre.X - 0.65f, centre.Z - 0.65f, new Vector2(1.3f, 1.3f));
        }

        var field = GroundDistanceField.From(terrain, source, fence);

        Assert.False(field.IsReachable(terrain.Index(10, 18)));
        Assert.False(float.IsInfinity(field.ApproachMeters(terrain.CellCenter(10, 10), new Vector2(1.3f, 1.3f), 1.25f)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(5, true)]
    public void ARampNeedsRoomForARobotBetweenItsSides(int rampWidth, bool climbable)
    {
        // Level 1 on z >= 10; the only way up is a 4-long Ramp up +Z. Its sides are walls once
        // they rise above a Robot's climb, so a Ramp one cell wide is too narrow.
        var terrain = MapTerrain.CreateFlat(20, 20);
        for (int z = 10; z < 20; z++)
        {
            for (int x = 0; x < 20; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        terrain.AddRamp(new MapRamp(0, 8, 6, rampWidth, 4, RampUphill.PlusZ));
        var field = GroundDistanceField.From(terrain, terrain.Index(2, 2));

        Assert.Equal(climbable, field.IsReachable(terrain.Index(10, 15)));
    }
}
