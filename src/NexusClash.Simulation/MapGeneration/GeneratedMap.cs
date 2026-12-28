using System.Collections.Generic;
using System.Linq;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// A finished Map: its terrain, Obstacles, its HQ positions (one per Side) and its Clusters, plus its seed.
/// <see cref="Fingerprint"/> hashes everything that shapes play, so two machines (or two test
/// runs) can tell whether they built the same Map. Tests may also author a map directly.
/// </summary>
public sealed class GeneratedMap
{
    public GeneratedMap(
        MapSettings settings,
        int seed,
        int attempt,
        MapTerrain terrain,
        Vector3 playerHq,
        Vector3 orangeHq,
        IReadOnlyList<GeneratedCluster> clusters,
        FairnessReport? fairness = null,
        IReadOnlyList<GeneratedObstacle>? obstacles = null,
        IReadOnlyList<Vector3>? extraHqs = null,
        IReadOnlyList<ReservedPlace>? reserved = null,
        GeneratedFill? fill = null)
    {
        Settings = settings;
        Seed = seed;
        Attempt = attempt;
        Terrain = terrain;
        PlayerHq = playerHq;
        OrangeHq = orangeHq;
        Clusters = clusters;
        Obstacles = obstacles ?? System.Array.Empty<GeneratedObstacle>();
        ExtraHqs = extraHqs ?? System.Array.Empty<Vector3>();
        Reserved = reserved ?? System.Array.Empty<ReservedPlace>();
        Fairness = fairness;
        Fill = fill;
        Fingerprint = MapFingerprint.Compute(this);
    }

    private GeneratedMap(GeneratedMap whole, IReadOnlyCollection<int> gone)
    {
        Settings = whole.Settings;
        Seed = whole.Seed;
        Attempt = whole.Attempt;
        Terrain = whole.Terrain.With(gone.Select(number => whole.Obstacles[number]));
        PlayerHq = whole.PlayerHq;
        OrangeHq = whole.OrangeHq;
        Clusters = whole.Clusters;
        Obstacles = [.. whole.Obstacles.Where((_, number) => !gone.Contains(number))];
        ExtraHqs = whole.ExtraHqs;
        Reserved = whole.Reserved;
        Fairness = whole.Fairness;
        Fill = whole.Fill;
        Fingerprint = whole.Fingerprint;
    }

    /// <summary>This Map with <paramref name="fill"/> on it.</summary>
    internal GeneratedMap With(GeneratedFill fill) =>
        new(Settings, Seed, Attempt, Terrain, PlayerHq, OrangeHq, Clusters, Fairness, Obstacles, ExtraHqs, Reserved, fill);

    /// <summary>What <see cref="Without"/> gave last, as a match and its views ask for the same again and again.</summary>
    private volatile Opened? _lastOpened;

    private sealed record Opened(int[] Gone, GeneratedMap Map);

    /// <summary>
    /// This Map as it is once the Obstacles numbered <paramref name="gone"/> are, with open ground where they stood; itself when none is. It keeps the
    /// <see cref="Fingerprint"/> of the whole Map, which tells what was generated. Numbers always count the Obstacles of the whole Map.
    /// </summary>
    public GeneratedMap Without(IReadOnlyCollection<int> gone)
    {
        System.ArgumentNullException.ThrowIfNull(gone);
        if (gone.Count == 0)
        {
            return this;
        }

        if (_lastOpened is Opened last && last.Gone.SequenceEqual(gone))
        {
            return last.Map;
        }

        GeneratedMap opened = new(this, gone);
        _lastOpened = new Opened([.. gone], opened);
        return opened;
    }

    public MapSettings Settings { get; }

    /// <summary>The Map seed the Host chose.</summary>
    public int Seed { get; }

    /// <summary>Which re-roll produced this Map: 0 is the Map seed itself.</summary>
    public int Attempt { get; }

    public MapTerrain Terrain { get; }
    public Vector3 PlayerHq { get; }
    public Vector3 OrangeHq { get; }

    /// <summary>The HQ positions of the Sides after Orange (Lime, then Magenta), when the match has them.</summary>
    public IReadOnlyList<Vector3> ExtraHqs { get; }

    /// <summary>How many HQs, and so Sides, the Map was made for.</summary>
    public int HqCount => 2 + ExtraHqs.Count;
    public IReadOnlyList<GeneratedCluster> Clusters { get; }
    public IReadOnlyList<GeneratedObstacle> Obstacles { get; }

    /// <summary>The places the Map keeps free, set by set (<see cref="MapGenerationRules.Reserved"/>).</summary>
    public IReadOnlyList<ReservedPlace> Reserved { get; }

    /// <summary>The fairness measurements the Map passed, or null for an authored map.</summary>
    public FairnessReport? Fairness { get; }

    /// <summary>What covers it between everything else; null for open country.</summary>
    public GeneratedFill? Fill { get; }

    /// <summary>A hex hash of the settings, terrain, Obstacles, HQs, Clusters, the places kept free and what covers it.</summary>
    public string Fingerprint { get; }

    /// <summary>Width (X) and Depth (Z) of the Map's bounds in metres, centred on the origin.</summary>
    public Vector2 Size => Terrain.Size;

    public Vector3 GetHqPosition(SideId side) => side switch
    {
        SideId.Cyan => PlayerHq,
        SideId.Orange => OrangeHq,
        _ => ExtraHqs[(int)side - 2],
    };
}
