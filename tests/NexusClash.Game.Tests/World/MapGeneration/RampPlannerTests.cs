using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// How many Ramps <see cref="RampPlanner"/> gives a raised area and where (#114): one per stretch
/// of Cliff edge around it, at least one, placed at random but a minimum gap apart; an area with
/// too little room keeps the Ramps that fit and stays raised.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RampPlannerTests
{
    private const int MapSide = 120;

    [TestCase(20, 3)]
    [TestCase(40, 5)]
    [TestCase(60, 8)]
    public void ARaisedAreaGetsOneRampPerStretchOfCliffEdge(int side, int expected)
    {
        // A side × side plateau has 4 × side metres of Cliff edge; one Ramp per 30 m, rounded.
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules() with { CliffEdgePerRamp = 30f, RampMinGap = 8f };
        for (int seed = 1; seed <= 4; seed++)
        {
            MapTerrain terrain = Plateau(side, 1);

            AssertThat(RampPlanner.TryConnect(terrain, rules, new MapRandom(seed))).IsTrue();
            AssertThat(terrain.Ramps.Count).IsEqual(expected);
        }
    }

    [TestCase]
    public void ASmallRaisedAreaStillGetsOneRamp()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules() with { CliffEdgePerRamp = 200f };
        MapTerrain terrain = Plateau(12, 1);

        AssertThat(RampPlanner.TryConnect(terrain, rules, new MapRandom(7))).IsTrue();
        AssertThat(terrain.Ramps.Count).IsEqual(1);
    }

    [TestCase]
    public void AnAreasRampsKeepTheMinimumGapAndTheAreaKeepsWhatFits()
    {
        // Asks for far more Ramps than fit 15 m apart round a 40 m plateau.
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules() with { CliffEdgePerRamp = 2f, RampMinGap = 15f };
        for (int seed = 1; seed <= 4; seed++)
        {
            MapTerrain terrain = Plateau(40, 1);

            AssertThat(RampPlanner.TryConnect(terrain, rules, new MapRandom(seed))).IsTrue();
            AssertThat(terrain.Ramps.Count).IsBetween(2, 79);
            AssertThat(MinimumGap(terrain.Ramps)).IsGreaterEqual(15f);

            // Not lowered: the plateau's middle is still raised.
            AssertThat(terrain.LevelAt(terrain.Index(MapSide / 2, MapSide / 2))).IsEqual(1);
        }
    }

    [TestCase]
    public void UpperLevelsFollowTheSameRule()
    {
        // A 60 m level-1 plateau with a 24 m level-2 plateau in its middle: 96 m of edge, 3 Ramps.
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules() with { CliffEdgePerRamp = 30f, RampMinGap = 8f };
        MapTerrain terrain = Plateau(60, 1);
        Raise(terrain, 24, 2);

        AssertThat(RampPlanner.TryConnect(terrain, rules, new MapRandom(3))).IsTrue();
        AssertThat(terrain.Ramps.Count(ramp => ramp.LowLevel == 1)).IsEqual(3);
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
