using System.Numerics;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Cover;

/// <summary>Cover by area with sources of any kind: here air that a post gives its own Team, and shade that always falls to +X.</summary>
public sealed class CoverMapTests
{
    private static readonly DefinitionId _air = new("air");
    private static readonly DefinitionId _shade = new("shade");
    private static readonly TeamId _mine = new(0);
    private static readonly TeamId _theirs = new(1);
    private static readonly Vector2 _size = new(2f, 2f);
    private static readonly ValueList<CoverRecord> _airPost = [new CoverRecord { Kind = _air, Shape = CoverShape.Around, Share = 100, Reach = 4f, NeedsWork = true, IsForTeam = true }];

    [Fact]
    public void ASourceAroundABuildingCoversItsOwnTeamWhileItWorksAndGoesWithIt()
    {
        CoverMap map = NewMap();
        Vector3 beside = new(4.5f, 0f, 0.5f);

        Lay(map, Vector3.Zero, _mine);
        Assert.True(map.IsCovered(_air, beside, _mine));
        Assert.True(map.IsCovered(_air, Vector3.Zero, _mine));
        Assert.False(map.IsCovered(_air, beside, _theirs));
        Assert.False(map.IsCovered(_air, new Vector3(6.5f, 0f, 0.5f), _mine));

        Lay(map, Vector3.Zero, _mine, isWorking: false);
        Assert.False(map.IsCovered(_air, beside, _mine));

        Lay(map, Vector3.Zero, _theirs);
        Assert.Equal((false, true), (map.IsCovered(_air, beside, _mine), map.IsCovered(_air, beside, _theirs)));

        Lay(map, new Vector3(-12f, 0f, 0f), _theirs);
        Assert.Equal((false, true), (map.IsCovered(_air, beside, _theirs), map.IsCovered(_air, new Vector3(-12f, 0f, 0f), _theirs)));
    }

    [Fact]
    public void SharesOfSeveralSourcesAddUpBehindThemOnly()
    {
        CoverMap map = NewMap();
        ValueList<CoverRecord> half = [new CoverRecord { Kind = _shade, Shape = CoverShape.Behind, Share = 50, Reach = 6f }];
        void LayRocks(int count)
        {
            map.Begin(null);
            for (int i = 0; i < count; i++)
            {
                map.Put(new EntityId(i + 1), half, new Vector3(-3f * i, 0f, 0f), _size, TeamId.Neutral);
            }

            map.End();
        }

        LayRocks(1);
        Assert.False(map.IsCovered(_shade, new Vector3(2.5f, 0f, 0.5f), _mine));

        LayRocks(2);
        Assert.True(map.IsCovered(_shade, new Vector3(2.5f, 0f, 0.5f), _mine));
        Assert.False(map.IsCovered(_shade, new Vector3(-6.5f, 0f, 0.5f), _mine));
        Assert.False(map.IsCovered(_shade, new Vector3(2.5f, 0f, 3.5f), _mine));
        Assert.True(map.DependsOn(new EntityId(2), _shade, new Vector3(3f, 0f, 0f), _size, _mine));
    }

    [Fact]
    public void OnlyWhatChangedIsWorkedOutAgain()
    {
        CoverMap map = NewMap();
        void LayAll(int posts, float lastAt)
        {
            map.Begin(null);
            for (int i = 0; i < posts; i++)
            {
                map.Put(new EntityId(i + 1), _airPost, new Vector3(i == posts - 1 ? lastAt : i * 2f, 0f, 0f), _size, _mine);
            }

            map.End();
        }

        LayAll(1, 0f);
        long one = map.CellsCast;
        LayAll(8, 14f);
        long all = map.CellsCast;
        int version = map.Version;
        LayAll(8, 14f);
        Assert.Equal((all, version), (map.CellsCast, map.Version));

        LayAll(8, -10f);
        Assert.Equal(all + (2 * one), map.CellsCast);
    }

    [Fact]
    public void HighGroundCoversTheFootOfItsCliffOnTheFarSideOnly()
    {
        var terrain = MapTerrain.CreateFlat(32, 32);
        for (int z = 0; z < 32; z++)
        {
            for (int x = 10; x < 16; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        CoverMap map = new(terrain.Size, terrain, [new CoverKindRecord { Id = _shade, Yaw = (float)(SimMath.Pi / 2), GroundReach = 5f }]);
        map.Begin(null);
        map.End();

        Assert.True(map.IsCovered(_shade, new Vector3(0.5f, 0f, 0.5f), _mine));
        Assert.False(map.IsCovered(_shade, new Vector3(-0.5f, 0f, 0.5f), _mine));
        Assert.False(map.IsCovered(_shade, new Vector3(6.5f, 0f, 0.5f), _mine));
        Assert.False(map.IsCovered(_shade, new Vector3(-7.5f, 0f, 0.5f), _mine));
    }

    /// <summary>What stands still is named once, and still follows the wind as what is named every time does.</summary>
    [Fact]
    public void AStandingSourceTurnsWithTheWindAndCoversUntilItLeaves()
    {
        DefinitionId lee = new("lee");
        CoverMap map = new(new Vector2(40f, 40f), null, [new CoverKindRecord { Id = lee, Direction = CoverDirection.StormWind }]);
        EntityId tree = new(1);
        Vector3 ahead = new(0.5f, 0f, 2.5f);
        void Refresh(float? wind)
        {
            map.Begin(wind);
            map.End();
        }

        Refresh(null);
        map.Stand(tree, [new CoverRecord { Kind = lee, Shape = CoverShape.Behind, Share = 100, Reach = 6f }], Vector3.Zero, _size, TeamId.Neutral);
        Assert.False(map.IsCovered(lee, ahead, _mine));

        Refresh(0f);
        Assert.Equal((true, false), (map.IsCovered(lee, ahead, _mine), map.IsCovered(lee, -ahead, _mine)));
        Assert.True(map.DependsOn(tree, lee, ahead, Vector2.One, _mine));

        Refresh((float)SimMath.Pi);
        Assert.Equal((false, true), (map.IsCovered(lee, ahead, _mine), map.IsCovered(lee, -ahead, _mine)));

        map.Leave(tree);
        Assert.False(map.IsCovered(lee, -ahead, _mine));
    }

    private static CoverMap NewMap() => new(new Vector2(40f, 40f), null, [new CoverKindRecord { Id = _air }, new CoverKindRecord { Id = _shade, Yaw = (float)(SimMath.Pi / 2) }]);

    private static void Lay(CoverMap map, Vector3 at, TeamId team, bool isWorking = true)
    {
        map.Begin(null);
        map.Put(new EntityId(1), _airPost, at, _size, team, isWorking);
        map.End();
    }
}
