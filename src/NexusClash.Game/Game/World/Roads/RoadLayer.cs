using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Roads;
using NexusClash.World.Land;

namespace NexusClash.World.Roads;

/// <summary>
/// Draws the roads of some cells with one MultiMesh for each kind of piece, however many cells there are. Which piece a cell gets, and how it is
/// turned, follows from where its road leads. On a Ramp the pieces are slanted, not turned, so that their edges still meet.
/// </summary>
public sealed partial class RoadLayer : Node3D
{
    private const int FloatsPerPiece = 12;

    /// <summary>How much of the ground shows through a Track, which is only trodden, not dug.</summary>
    private const float TrackTransparency = 0.55f;

    /// <summary>How far from the middle of a cell the ground's height is taken for its slope: just inside, as the ground may jump at the edge.</summary>
    private const float SlopeReach = 0.49f;

    private static readonly RoadSides[] _turning = [RoadSides.South, RoadSides.East, RoadSides.North, RoadSides.West];

    /// <summary>The pieces and the sides they open to unturned.</summary>
    private static readonly (string Piece, RoadSides Open)[] _pieces =
    [
        ("Single", RoadSides.None), ("End", RoadSides.South), ("Straight", RoadSides.AlongZ), ("Turn", RoadSides.South | RoadSides.East),
        ("T", RoadSides.South | RoadSides.AlongX), ("Cross", RoadSides.AlongX | RoadSides.AlongZ),
    ];

    [Export] private PackedScene _dirt = null!;
    [Export] private PackedScene _paved = null!;
    [Export] private PackedScene _railBed = null!;
    /// <summary>Presses down what grows under the roads while they are only shown.</summary>
    [Export] private GroundMark _mark = null!;
    /// <summary>What everything here is drawn in; null for the pieces' own look.</summary>
    [Export] private Material? _look;
    /// <summary>How far over the ground it is drawn, so that what is planned shows over what lies there.</summary>
    [Export] private float _lift;

    private readonly Dictionary<(RoadKind Kind, string Piece), Batch> _batches = [];
    private readonly Dictionary<RoadKind, Material?> _covers = [];

    /// <summary>How many cells are drawn now, by piece.</summary>
    public IReadOnlyDictionary<(RoadKind Kind, string Piece), int> Shown => _batches.Where(batch => batch.Value.Count > 0).ToDictionary(batch => batch.Key, batch => batch.Value.Count);

    /// <summary>The look of everything here; null for the pieces' own.</summary>
    public Material? Look
    {
        get => _look;
        set
        {
            if (_look == value)
            {
                return;
            }

            _look = value;
            foreach (MultiMeshInstance3D mesh in _batches.Values.SelectMany(batch => batch.Meshes))
            {
                mesh.MaterialOverride = value;
            }
        }
    }

    /// <summary>Draws <paramref name="cover"/> over every road of <paramref name="kind"/> here, as mud over Dirt; null takes it off again.</summary>
    public void Cover(RoadKind kind, Material? cover)
    {
        if (_covers.GetValueOrDefault(kind) == cover)
        {
            return;
        }

        _covers[kind] = cover;
        foreach (MultiMeshInstance3D mesh in _batches.Where(batch => batch.Key.Kind == kind).SelectMany(batch => batch.Value.Meshes))
        {
            mesh.MaterialOverlay = cover;
        }
    }

    /// <summary>What lies over the roads of <paramref name="kind"/> now.</summary>
    public Material? CoverOf(RoadKind kind) => _covers.GetValueOrDefault(kind);

    /// <summary>The piece for a road that leads out on <paramref name="links"/>, and the quarter turns that bring it there.</summary>
    public static (string Piece, int Turns) PieceFor(RoadCell cell, RoadSides links)
    {
        if (cell.IsCrossing)
        {
            return ("Crossing", cell.RailsAlongX ? 1 : 0);
        }

        foreach ((string piece, RoadSides open) in _pieces)
        {
            for (int turns = 0; turns < _turning.Length; turns++)
            {
                if (Turned(open, turns) == links)
                {
                    return (piece, turns);
                }
            }
        }

        throw new ArgumentOutOfRangeException(nameof(links), links, "No road leads there.");
    }

    /// <summary>Draws those of <paramref name="shown"/> that have a road in <paramref name="codes"/>, joined to all the others in it.</summary>
    public void Draw(ReadOnlySpan<byte> codes, IEnumerable<int> shown, RoadCells cells, BuildGrid grid, MapTerrain? terrain)
    {
        Dictionary<(RoadKind Kind, string Piece), List<float>> placed = [];
        List<TakenGround> ground = [];
        foreach (int cell in shown)
        {
            RoadCell road = new(codes[cell]);
            if (road.Kind == RoadKind.None)
            {
                continue;
            }

            (string piece, int turns) = PieceFor(road, RoadLinks.Of(codes, cells, cell));
            if (!placed.TryGetValue((road.Kind, piece), out List<float>? places))
            {
                placed[(road.Kind, piece)] = places = [];
            }

            Vector3 middle = grid.CellCenter(cell % grid.CellsX, cell / grid.CellsX).ToGodot();
            Add(places, PlaceOf(middle, turns, terrain));
            ground.Add(new TakenGround(new Vector2(middle.X, middle.Z), Vector2.One * BuildGrid.CellSize));
        }

        _mark.Ground = ground;

        foreach (((RoadKind Kind, string Piece) key, Batch batch) in _batches)
        {
            if (!placed.ContainsKey(key))
            {
                batch.Show([]);
            }
        }

        foreach (((RoadKind Kind, string Piece) key, List<float> places) in placed)
        {
            if (!_batches.TryGetValue(key, out Batch? batch))
            {
                _batches[key] = batch = MakeBatch(key.Kind, key.Piece);
            }

            batch.Show([.. places]);
        }
    }

    private static RoadSides Turned(RoadSides open, int turns)
    {
        RoadSides turned = RoadSides.None;
        for (int i = 0; i < _turning.Length; i++)
        {
            if ((open & _turning[i]) != 0)
            {
                turned |= _turning[(i + turns) % _turning.Length];
            }
        }

        return turned;
    }

    private Transform3D PlaceOf(Vector3 center, int turns, MapTerrain? terrain)
    {
        var turn = new Basis(Vector3.Up, Mathf.Pi * 0.5f * turns);
        if (terrain == null)
        {
            return new Transform3D(turn, center + (Vector3.Up * _lift));
        }

        float slopeX = (HeightAt(new Vector3(SlopeReach, 0f, 0f)) - HeightAt(new Vector3(-SlopeReach, 0f, 0f))) / (2f * SlopeReach);
        float slopeZ = (HeightAt(new Vector3(0f, 0f, SlopeReach)) - HeightAt(new Vector3(0f, 0f, -SlopeReach))) / (2f * SlopeReach);
        var slant = new Basis(new Vector3(1f, slopeX, 0f), Vector3.Up, new Vector3(0f, slopeZ, 1f));
        return new Transform3D(slant * turn, new Vector3(center.X, HeightAt(Vector3.Zero) + _lift, center.Z));

        float HeightAt(Vector3 offset) => terrain.HeightAt((center + offset).ToNumerics());
    }

    /// <summary>As a MultiMesh's buffer has it: the three rows of the transform.</summary>
    private static void Add(List<float> places, Transform3D place)
    {
        for (int row = 0; row < 3; row++)
        {
            places.Add(place.Basis.X[row]);
            places.Add(place.Basis.Y[row]);
            places.Add(place.Basis.Z[row]);
            places.Add(place.Origin[row]);
        }
    }

    private Batch MakeBatch(RoadKind kind, string piece)
    {
        Node library = (kind switch { RoadKind.Dirt or RoadKind.Track => _dirt, RoadKind.Paved => _paved, _ => _railBed }).Instantiate();
        List<MultiMeshInstance3D> meshes = [];
        foreach (MeshInstance3D part in library.GetNode(piece).FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            // Every part of an exported model has its origin where the piece has it.
            MultiMeshInstance3D drawn = new()
            {
                Name = $"{kind}{piece}{meshes.Count}",
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = part.Mesh },
                MaterialOverride = _look,
                MaterialOverlay = CoverOf(kind),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transparency = kind == RoadKind.Track && _look == null ? TrackTransparency : 0f,
            };
            AddChild(drawn);
            meshes.Add(drawn);
        }

        library.Free();
        return new Batch(meshes);
    }

    /// <summary>All the cells with one piece, once for each mesh it is made of.</summary>
    private sealed class Batch(List<MultiMeshInstance3D> meshes)
    {
        public List<MultiMeshInstance3D> Meshes { get; } = meshes;

        public int Count { get; private set; }

        public void Show(float[] places)
        {
            Count = places.Length / FloatsPerPiece;
            foreach (MultiMeshInstance3D mesh in Meshes)
            {
                mesh.Visible = Count > 0;
                mesh.Multimesh.InstanceCount = Count;
                if (Count > 0)
                {
                    mesh.Multimesh.Buffer = places;
                }
            }
        }
    }
}
