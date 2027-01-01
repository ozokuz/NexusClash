using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.Tests.World.Land;
using NexusClash.World.Masses;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Masses;

[TestSuite]
[RequireGodotRuntime]
public sealed class DriftFieldTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>However its edge swings, snow stands on every cell that blocks and on none where one can walk, also where either is a single cell.</summary>
    [TestCase]
    public void SnowStandsOnWhatBlocksAndNowhereElse()
    {
        MatchController match = LandMatch.Start(out _host, world: "long_frost");
        MapTerrain terrain = match.Map!.Terrain;
        DriftField field = new(terrain, CoverOf);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                float height = field.HeightAt((x * 2) + 1, (z * 2) + 1);
                if (CoverOf(x, z) == DriftField.Cover.Open)
                {
                    AssertThat(height).IsLess(0f);
                }
                else
                {
                    AssertThat(height).IsGreater(0.3f);
                }
            }
        }

        // Blocks of four, strips of one cell, and single cells.
        static DriftField.Cover CoverOf(int x, int z) => ((x / 4) + (z / 4)) % 3 == 0 || x % 9 == 0 ? DriftField.Cover.Snow : x % 7 == 3 && z % 5 == 2 ? DriftField.Cover.Tree : DriftField.Cover.Open;
    }
}
