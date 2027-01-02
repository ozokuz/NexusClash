using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Matches on a small Map with ground that a tide closes: two hills with mud between them (x from -8 to 8), a dry way along its northern edge (z above 24), and deep mud in the middle (x and z within 2).
/// </summary>
internal static class TestTides
{
    public const int Low = 1;
    public const int Deep = 2;
    public const int LowMask = 1 << (Low - 1);
    public const int DeepMask = 1 << (Deep - 1);

    /// <summary>The turn in which the mud is open, and the one in which it is closed.</summary>
    public const int Out = 0;
    public const int In = 1;

    /// <summary>100 s of low water and 50 s of high water.</summary>
    public static readonly TimedGroundRecord Tide = new()
    {
        Turns = [new GroundTurn(100, DeepMask), new GroundTurn(50, LowMask | DeepMask)],
        WarnSeconds = 20,
        HarmPercent = 50,
        SpareSeconds = 3,
        Stilts = new StiltsRecord([new(new DefinitionId("wood"), 20)], 2, LowMask),
    };

    public static MatchDefinitions Definitions()
    {
        MatchDefinitions plain = TestMatches.Definitions();
        return plain.With(environments: [TestMatches.Forest with { TimedGround = Tide }]);
    }

    public static Match Begin(MatchDefinitions? definitions = null)
    {
        GeneratedMap map = Map();
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false }, definitions ?? Definitions(), TestMaps.Pathfinder(map.Terrain));
    }

    /// <summary>
    /// A colony of Long Combined on the same Map, whose Storms are nothing but a flood: their Omen opens even the deep mud, and while one is on all the mud is closed.
    /// </summary>
    public static Match BeginColony()
    {
        EnvironmentRecord forest = TestColonies.PlayedWorld(TestColonies.ForestWorld);
        HazardRecord flood = new() { Id = new DefinitionId("flood"), Flood = new FloodRecord(0, LowMask | DeepMask) };
        return TestColonies.BeginIn(Map(), forest with { TimedGround = Tide, Storm = forest.Storm! with { Hazards = [flood] } }, TestFactions.Clankers);
    }

    private static GeneratedMap Map()
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 0; z < 56; z++)
        {
            for (int x = 24; x < 40; x++)
            {
                terrain.SetMark(terrain.Index(x, z), x is >= 30 and < 34 && z is >= 30 and < 34 ? Deep : Low);
            }
        }

        return new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-20f, 0f, -20f), new Vector3(20f, 0f, -20f), []);
    }
}
