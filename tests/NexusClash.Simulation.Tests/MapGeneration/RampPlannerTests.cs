using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// How many Ramps <see cref="RampPlanner"/> gives a raised area and where (#114): one per stretch
/// of Cliff edge around it, at least one, placed at random but a minimum gap apart; an area with
/// too little room keeps the Ramps that fit and stays raised.
/// </summary>
public sealed class RampPlannerTests
{
    private const int MapSide = 120;

    [Theory]
    [InlineData(20, 3)]
    [InlineData(40, 5)]
    [InlineData(60, 8)]
    public void ARaisedAreaGetsOneRampPerStretchOfCliffEdge(int side, int expected)
    {
        // A side × side plateau has 4 × side metres of Cliff edge; one Ramp per 30 m, rounded.
        MapGenerationRules rules = TestMapRules.Shipped() with { CliffEdgePerRamp = 30f, RampMinGap = 8f };
        for (int seed = 1; seed <= 4; seed++)
        {
            MapTerrain terrain = Plateau(side, 1);

            Assert.True(RampPlanner.TryConnect(terrain, rules, new MapRandom(seed)));
            Assert.Equal(expected, terrain.Ramps.Count);
        }
    }

    [Fact]
    public void ASmallRaisedAreaStillGetsOneRamp()
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { CliffEdgePerRamp = 200f };
        MapTerrain terrain = Plateau(12, 1);

        Assert.True(RampPlanner.TryConnect(terrain, rules, new MapRandom(7)));
        Assert.Single(terrain.Ramps);
    }

    [Fact]
    public void AnAreasRampsKeepTheMinimumGapAndTheAreaKeepsWhatFits()
    {
        // Asks for far more Ramps than fit 15 m apart round a 40 m plateau.
        MapGenerationRules rules = TestMapRules.Shipped() with { CliffEdgePerRamp = 2f, RampMinGap = 15f };
        for (int seed = 1; seed <= 4; seed++)
        {
            MapTerrain terrain = Plateau(40, 1);

            Assert.True(RampPlanner.TryConnect(terrain, rules, new MapRandom(seed)));
            Assert.InRange(terrain.Ramps.Count, 2, 79);
            Assert.True(MinimumGap(terrain.Ramps) >= 15f);

            // Not lowered: the plateau's middle is still raised.
            Assert.Equal(1, terrain.LevelAt(terrain.Index(MapSide / 2, MapSide / 2)));
        }
    }

    [Fact]
    public void UpperLevelsFollowTheSameRule()
    {
        // A 60 m level-1 plateau with a 24 m level-2 plateau in its middle: 96 m of edge, 3 Ramps.
        MapGenerationRules rules = TestMapRules.Shipped() with { CliffEdgePerRamp = 30f, RampMinGap = 8f };
        MapTerrain terrain = Plateau(60, 1);
        Raise(terrain, 24, 2);

        Assert.True(RampPlanner.TryConnect(terrain, rules, new MapRandom(3)));
        Assert.Equal(3, terrain.Ramps.Count(ramp => ramp.LowLevel == 1));
    }

    private static MapTerrain Plateau(int side, int level)
    {
        var terrain = MapTerrain.CreateFlat(MapSide, MapSide);
        Raise(terrain, side, level);
        return terrain;
    }

    /// <summary>Raises a centred side × side square to <paramref name="level"/>.</summary>
    private static void Raise(MapTerrain terrain, int side, int level)
    {
        int min = (MapSide - side) / 2;
        for (int z = min; z < min + side; z++)
        {
            for (int x = min; x < min + side; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), level);
            }
        }
    }

    private static float MinimumGap(IReadOnlyList<MapRamp> ramps)
    {
        float least = float.PositiveInfinity;
        for (int a = 0; a < ramps.Count; a++)
        {
            for (int b = a + 1; b < ramps.Count; b++)
            {
                float dx = Centre(ramps[a]).X - Centre(ramps[b]).X;
                float dz = Centre(ramps[a]).Z - Centre(ramps[b]).Z;
                least = Math.Min(least, MathF.Sqrt(dx * dx + dz * dz) * MapTerrain.CellSize);
            }
        }

        return least;
    }

    private static (float X, float Z) Centre(MapRamp ramp) => (ramp.MinX + ramp.SizeX * 0.5f, ramp.MinZ + ramp.SizeZ * 0.5f);
}
