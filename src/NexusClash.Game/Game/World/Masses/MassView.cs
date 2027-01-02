using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// Draws the pieces of a fill that join into one mass (<see cref="MassLook"/>), such as a field of rock, as a single wall and top without gaps. <see cref="DepositBatches"/> hands it the Deposits of such a
/// fill, so it shows what the local viewer knows: a piece taken out of sight stands until they see its place. The Map is drawn in squares, each one mesh, so that the camera leaves out what it doesn't see.
/// A piece that goes changes the columns over it and the sides of those beside them, and only the squares that hold these are built again, a few milliseconds of them in each frame.
/// </summary>
public sealed partial class MassView : Node3D
{
    /// <summary>How long and wide the squares are, in cells.</summary>
    private const int PartCells = 16;

    /// <summary>How long a frame may go on building squares, once it has built one.</summary>
    private const double FrameMilliseconds = 3.0;

    /// <summary>How far outside the rock a mark is drawn, in metres.</summary>
    private const float MarkLift = 0.04f;

    /// <summary>How finely a line of sight or of the cursor is followed, in metres.</summary>
    private const float RayStep = 0.15f;

    /// <summary>How far from the camera the light of a crystal begins to fade.</summary>
    private const float LightFade = 60f;

    /// <summary>How far inside the mass a crystal stands at least, in metres, and one cell in how many tries to have one.</summary>
    private const float CrystalDepth = 2.2f;
    private const float CrystalChance = 0.12f;

    private readonly MapTerrain _terrain;
    private readonly MassLook _look;
    private readonly MassColumns _columns;
    private readonly MassMesh _mesh;
    private readonly Part[] _parts;
    private readonly int _partsX;
    private readonly Queue<Part> _toBuild = new();

    /// <summary>For the cells that rock beyond the edge of the Map belongs to, the squares that it and the columns beside it are in.</summary>
    private readonly Dictionary<int, HashSet<Part>> _partsBeyond = [];

    /// <summary>The pieces over each cell, and how many of them stand and are gone, as far as the viewer knows.</summary>
    private readonly List<Deposit>?[] _pieces;
    private readonly byte[] _standing;
    private readonly byte[] _broken;
    private readonly Dictionary<Deposit, Shown> _shown = [];
    private readonly List<OmniLight3D> _lights = [];
    private readonly MassMesh.Neighbour[] _beside = new MassMesh.Neighbour[6];
    private bool _isBuilt;
    private GameSettings? _settings;

    /// <summary>How a piece is drawn now.</summary>
    private readonly record struct Shown(bool IsStanding, bool IsBroken, Material? Mark);

    private MassView(GeneratedMap map, MassLook look)
    {
        _terrain = map.Terrain;
        _look = look;
        _columns = new MassColumns(map.Terrain, map.Fill!, cell => _standing![cell] == 0, look.IsDrift || look.IsHeap ? CellsOfOthers(map).Contains : null, look.IsHeap, look.IsDune);
        _mesh = new MassMesh(_columns, look, IsStanding);
        _pieces = new List<Deposit>?[_terrain.CellCount];
        _standing = new byte[_terrain.CellCount];
        _broken = new byte[_terrain.CellCount];
        _partsX = PartOf(_terrain.CellsX - 1) + 1;
        _parts = new Part[_partsX * (PartOf(_terrain.CellsZ - 1) + 1)];
        for (int i = 0; i < _parts.Length; i++)
        {
            _parts[i] = new Part(i % _partsX * PartCells, i / _partsX * PartCells);
        }

        foreach (Part part in _parts)
        {
            FindPartsBeyond(part);
        }

        // It goes on while the game is paused, as do Orders to clear.
        ProcessMode = ProcessModeEnum.Always;
        PlaceCrystals(map.Fill!);
        PlaceBlocks();
    }

    /// <summary>Its colour on the Minimap.</summary>
    public Color MapColour => _look.MapColour;

    /// <summary>How many squares were built so far.</summary>
    public int Builds { get; private set; }

    /// <summary>The pieces that stand, as far as the viewer knows.</summary>
    public IEnumerable<Deposit> Standing => _shown.Where(shown => shown.Value.IsStanding).Select(shown => shown.Key);

    /// <summary>The view of the fill of <paramref name="map"/>.</summary>
    public static MassView Create(GeneratedMap map, MassLook look)
    {
        ArgumentNullException.ThrowIfNull(map);
        return new MassView(map, look) { Name = "Mass" };
    }

    public override void _EnterTree()
    {
        _settings = GameSettings.From(this);
        if (_settings != null)
        {
            _settings.Quality.Changed += ApplyQuality;
            ApplyQuality();
        }
    }

    public override void _ExitTree()
    {
        if (_settings != null)
        {
            _settings.Quality.Changed -= ApplyQuality;
            _settings = null;
        }
    }

    public override void _Process(double delta) => BuildChanged(_isBuilt ? FrameMilliseconds : double.MaxValue);

    /// <summary>Builds every square that has changed now, not over the next frames.</summary>
    public void BuildAll() => BuildChanged(double.MaxValue);

    /// <summary>Draws <paramref name="piece"/> as the viewer knows it. True when it stands now and didn't, or the other way round.</summary>
    internal bool Show(Deposit piece)
    {
        bool isKnown = _shown.TryGetValue(piece, out Shown before);
        Shown now = new(piece.IsRenderedForPlayer, piece.IsShownDepleted, piece.Mark ?? piece.Outline);
        if (isKnown && now == before)
        {
            return false;
        }

        if (!isKnown)
        {
            foreach (int cell in CellsUnder(piece))
            {
                (_pieces[cell] ??= []).Add(piece);
            }
        }

        _shown[piece] = now;
        Change(piece, before, now);
        return now.IsStanding != before.IsStanding;
    }

    /// <summary>Forgets <paramref name="piece"/>. True when it stood.</summary>
    internal bool Remove(Deposit piece)
    {
        if (!_shown.Remove(piece, out Shown before))
        {
            return false;
        }

        foreach (int cell in CellsUnder(piece))
        {
            _pieces[cell]!.Remove(piece);
        }

        Change(piece, before, default);
        return before.IsStanding;
    }

    /// <summary>True where the rock runs on over a place beyond the edge of the Map.</summary>
    internal bool RunsOnOver(Vector2 place)
    {
        (int x, int z) = _columns.At(place.X, place.Y);
        return _columns.RunsOnAt(x, z);
    }

    /// <summary>The piece that a ray meets first, and how far away; null when it meets none within <paramref name="reach"/>. Where two lie over a cell it is the one whose middle is nearer.
    /// Rock beyond the edge of the Map is no piece, and the ray goes through it.</summary>
    internal (Deposit Deposit, float Distance)? FirstOn(Vector3 from, Vector3 direction, float reach)
    {
        if (Follow(from, direction, reach, withBeyond: false) is not (float distance, int cell))
        {
            return null;
        }

        Vector3 at = from + (direction * distance);
        Deposit piece = _pieces[cell]!.Where(piece => _shown[piece].IsStanding).MinBy(piece => (piece.GlobalPosition with { Y = at.Y }).DistanceSquaredTo(at))!;
        return (piece, distance);
    }

    /// <summary>True when rock stands between two points.</summary>
    internal bool IsBetween(Vector3 from, Vector3 to) => Follow(from, from.DirectionTo(to), from.DistanceTo(to), withBeyond: true) != null;

    private (float Distance, int Cell)? Follow(Vector3 from, Vector3 direction, float reach, bool withBeyond)
    {
        // Above the highest top there is nothing to meet, and nothing under the ground either.
        float start = from.Y > _columns.Highest ? direction.Y < 0f ? (_columns.Highest - from.Y) / direction.Y : float.PositiveInfinity : 0f;
        float end = direction.Y > 0f ? Mathf.Min(reach, (_columns.Highest - from.Y) / direction.Y) : direction.Y < 0f ? Mathf.Min(reach, -from.Y / direction.Y) : reach;
        for (float along = start; along <= end; along += RayStep)
        {
            Vector3 at = from + (direction * along);
            (int x, int z) = _columns.At(at.X, at.Z);
            if (IsStanding(x, z) && (withBeyond || !_columns.IsBeyond(x, z)) && at.Y < _columns.TopOf(x, z) && at.Y > _columns.GroundAt(_columns.CellOf(x, z)))
            {
                return (along, _columns.CellOf(x, z));
            }
        }

        return null;
    }

    /// <summary>True where a column is drawn. Beyond the edge of the Map it stays when somebody takes out the piece it belongs to, as nobody can reach it.</summary>
    private bool IsStanding(int x, int z)
    {
        if (!_columns.IsIn(x, z))
        {
            return false;
        }

        int cell = _columns.CellOf(x, z);
        return _columns.IsBeyond(x, z) ? _columns.RunsOnAt(x, z) && (_standing[cell] > 0 || _broken[cell] > 0) : _standing[cell] > 0;
    }

    private void Change(Deposit piece, Shown before, Shown now)
    {
        bool isShapeChanged = before.IsStanding != now.IsStanding || before.IsBroken != now.IsBroken;
        int minX = int.MaxValue;
        int minZ = int.MaxValue;
        int maxX = int.MinValue;
        int maxZ = int.MinValue;
        foreach (int cell in CellsUnder(piece))
        {
            _standing[cell] = (byte)(_standing[cell] + (now.IsStanding ? 1 : 0) - (before.IsStanding ? 1 : 0));
            _broken[cell] = (byte)(_broken[cell] + (now.IsBroken ? 1 : 0) - (before.IsBroken ? 1 : 0));
            minX = Math.Min(minX, _terrain.XOf(cell));
            maxX = Math.Max(maxX, _terrain.XOf(cell));
            minZ = Math.Min(minZ, _terrain.ZOf(cell));
            maxZ = Math.Max(maxZ, _terrain.ZOf(cell));
            if (isShapeChanged && _partsBeyond.TryGetValue(cell, out HashSet<Part>? beyond))
            {
                foreach (Part part in beyond)
                {
                    Await(part, isShapeChanged);
                }
            }
        }

        // The columns beside the piece get other sides, and may be in the next square.
        for (int partZ = PartOf(Math.Max(0, minZ - 1)); partZ <= PartOf(Math.Min(_terrain.CellsZ - 1, maxZ + 1)); partZ++)
        {
            for (int partX = PartOf(Math.Max(0, minX - 1)); partX <= PartOf(Math.Min(_terrain.CellsX - 1, maxX + 1)); partX++)
            {
                Await(_parts[(partZ * _partsX) + partX], isShapeChanged);
            }
        }
    }

    private void Await(Part part, bool isShapeChanged)
    {
        part.IsShapeOld |= isShapeChanged;
        if (!part.IsWaiting)
        {
            part.IsWaiting = true;
            _toBuild.Enqueue(part);
        }
    }

    private void FindPartsBeyond(Part part)
    {
        foreach ((int x, int z) in ColumnsIn(part))
        {
            if (!_columns.RunsOnAt(x, z))
            {
                continue;
            }

            int cell = _columns.CellOf(x, z);
            HashSet<Part> parts = _partsBeyond.TryGetValue(cell, out HashSet<Part>? known) ? known : _partsBeyond[cell] = [];
            parts.Add(part);
            for (int side = 0; side < _beside.Length; side++)
            {
                (int nextX, int nextZ) = MassColumns.Beside(x, z, side);
                parts.Add(_parts[(PartOf(Math.Clamp(nextZ, 0, _terrain.CellsZ - 1)) * _partsX) + PartOf(Math.Clamp(nextX, 0, _terrain.CellsX - 1))]);
            }
        }
    }

    private void BuildChanged(double milliseconds)
    {
        long start = Stopwatch.GetTimestamp();
        while (_toBuild.TryDequeue(out Part? part))
        {
            _isBuilt = true;
            part.IsWaiting = false;
            if (part.IsShapeOld)
            {
                BuildShape(part);
                part.IsShapeOld = false;
                Builds++;
            }

            BuildMarks(part);
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= milliseconds)
            {
                return;
            }
        }
    }

    private void BuildShape(Part part)
    {
        foreach ((int x, int z) in ColumnsIn(part))
        {
            if (IsStanding(x, z))
            {
                LookBeside(x, z);
                _mesh.Add(x, z, _beside);
            }
        }

        if (_look.IsHeap)
        {
            foreach (Block block in part.Blocks.Where(IsStanding))
            {
                _mesh.AddModel(_blockFacets[block.Kind], block.Place, block.X, block.Z);
            }
        }

        part.Drawn = Draw(part.Drawn, _mesh.Take(), _look.Material);
        part.Shade = Draw(part.Shade, _mesh.TakeShade(), null);
        if (part.Drawn != null && part.Shade != null)
        {
            part.Drawn.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            part.Shade.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        }

        foreach ((Node3D crystal, int[] cells) in part.Crystals)
        {
            crystal.Visible = cells.All(cell => _standing[cell] > 0);
        }

        if (!_look.IsHeap)
        {
            ShowBlocks(part);
        }
    }

    /// <summary>Draws a skin of its material over the columns of every piece that is marked, a mesh for each material.</summary>
    private void BuildMarks(Part part)
    {
        Dictionary<Material, List<(int X, int Z)>> marked = [];
        foreach ((int x, int z) in ColumnsIn(part))
        {
            if (!_columns.IsBeyond(x, z) && IsStanding(x, z) && MarkOn(_columns.CellOf(x, z)) is Material mark)
            {
                (marked.TryGetValue(mark, out List<(int, int)>? columns) ? columns : marked[mark] = []).Add((x, z));
            }
        }

        foreach (Material gone in part.Marks.Keys.Where(mark => !marked.ContainsKey(mark)).ToArray())
        {
            Draw(part.Marks[gone], null, null);
            part.Marks.Remove(gone);
        }

        foreach ((Material mark, List<(int X, int Z)> columns) in marked)
        {
            foreach ((int x, int z) in columns)
            {
                LookBeside(x, z);
                _mesh.Add(x, z, _beside, MarkLift, withOre: false);
            }

            _mesh.TakeShade()?.Dispose();
            MeshInstance3D drawn = Draw(part.Marks.GetValueOrDefault(mark), _mesh.Take(), mark)!;
            drawn.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            part.Marks[mark] = drawn;
        }
    }

    private Material? MarkOn(int cell)
    {
        foreach (Deposit piece in _pieces[cell]!)
        {
            if (_shown[piece] is { IsStanding: true, Mark: Material mark })
            {
                return mark;
            }
        }

        return null;
    }

    private MeshInstance3D? Draw(MeshInstance3D? drawn, ArrayMesh? mesh, Material? material)
    {
        if (mesh == null)
        {
            drawn?.QueueFree();
            return null;
        }

        if (drawn == null)
        {
            drawn = new MeshInstance3D { MaterialOverride = material };
            AddChild(drawn);
        }

        // Freed here, as many would wait for .NET's finalizer.
        Mesh? before = drawn.Mesh;
        drawn.Mesh = mesh;
        before?.Dispose();
        return drawn;
    }

    private void LookBeside(int x, int z)
    {
        for (int side = 0; side < _beside.Length; side++)
        {
            (int nextX, int nextZ) = MassColumns.Beside(x, z, side);
            _beside[side] = IsStanding(nextX, nextZ) ? MassMesh.Neighbour.Standing
                : _columns.IsIn(nextX, nextZ) && _broken[_columns.CellOf(nextX, nextZ)] > 0 ? MassMesh.Neighbour.Broken
                : MassMesh.Neighbour.None;
        }
    }

    /// <summary>The columns of a square, and beyond the edge of the Map those that belong to its cells.</summary>
    private IEnumerable<(int X, int Z)> ColumnsIn(Part part)
    {
        int minX = part.FirstX == 0 ? -MassColumns.Beyond : part.FirstX;
        int minZ = part.FirstZ == 0 ? -MassColumns.Beyond : part.FirstZ;
        int endX = part.FirstX + PartCells >= _terrain.CellsX ? _terrain.CellsX + MassColumns.Beyond : part.FirstX + PartCells;
        int endZ = part.FirstZ + PartCells >= _terrain.CellsZ ? _terrain.CellsZ + MassColumns.Beyond : part.FirstZ + PartCells;
        for (int z = minZ; z < endZ; z++)
        {
            for (int x = minX; x < endX; x++)
            {
                yield return (x, z);
            }
        }
    }

    private IEnumerable<int> CellsUnder(Deposit piece)
    {
        _terrain.CellRange(piece.GlobalPosition.ToNumerics(), piece.FootprintSize.X * 0.5f, piece.FootprintSize.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = Math.Max(0, minZ); z <= Math.Min(_terrain.CellsZ - 1, maxZ); z++)
        {
            for (int x = Math.Max(0, minX); x <= Math.Min(_terrain.CellsX - 1, maxX); x++)
            {
                yield return _terrain.Index(x, z);
            }
        }
    }

    private static int PartOf(int cell) => cell / PartCells;

    // --- Crystals ---

    private void PlaceCrystals(GeneratedFill fill)
    {
        if (_look.Crystals.Length == 0)
        {
            return;
        }

        List<Vector2> taken = [];
        for (int cell = 0; cell < _terrain.CellCount; cell++)
        {
            (int x, int z) = (_terrain.XOf(cell), _terrain.ZOf(cell));
            Vector2 at = _columns.MiddleOf(x, z);
            if (!fill.Covers(cell) || LandNoise.Hash(x, z, 77) > CrystalChance || _columns.DepthAt(cell) < CrystalDepth || taken.Exists(other => other.DistanceTo(at) < _look.CrystalSpacing))
            {
                continue;
            }

            taken.Add(at);
            Node3D crystal = _look.Crystals[(x + z) % _look.Crystals.Length].Instantiate<Node3D>();
            float size = 0.75f + (LandNoise.Hash(x, z, 79) * 0.5f);
            crystal.Position = new Vector3(at.X, _columns.TopOf(x, z) - 0.4f, at.Y);
            crystal.Rotation = new Vector3(0f, LandNoise.Hash(x, z, 78) * Mathf.Tau, 0f);
            crystal.Scale = Vector3.One * size;
            crystal.Visible = false;
            AddChild(crystal);
            OmniLight3D light = new()
            {
                Position = Vector3.Up * 2.2f / size,
                LightColor = _look.CrystalLight,
                LightEnergy = _look.CrystalLightEnergy,
                OmniRange = _look.CrystalLightReach,
                LightSpecular = 0f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = LightFade,
            };
            _lights.Add(light);
            crystal.AddChild(light);
            _parts[(PartOf(z) * _partsX) + PartOf(x)].Crystals.Add((crystal, [cell, _columns.CellOf(x - 1, z), _columns.CellOf(x + 1, z), _columns.CellOf(x, z - 1), _columns.CellOf(x, z + 1)]));
        }
    }

    private void ApplyQuality()
    {
        foreach (OmniLight3D light in _lights)
        {
            light.Visible = _settings!.Quality.Value != QualityPreset.Low;
        }
    }

    /// <summary>A square of the Map, by its first cell.</summary>
    private sealed class Part(int firstX, int firstZ)
    {
        public int FirstX { get; } = firstX;
        public int FirstZ { get; } = firstZ;
        public MeshInstance3D? Drawn { get; set; }

        /// <summary>What throws its shadow.</summary>
        public MeshInstance3D? Shade { get; set; }
        public Dictionary<Material, MeshInstance3D> Marks { get; } = [];

        /// <summary>The crystals on it, each with the cells it stands on.</summary>
        public List<(Node3D Drawn, int[] Cells)> Crystals { get; } = [];

        /// <summary>The blocks on it, each with the column it stands on.</summary>
        public List<Block> Blocks { get; } = [];

        /// <summary>What draws them, one for each mesh of each kind.</summary>
        public Dictionary<(int Kind, int Mesh), MultiMesh> BlockMeshes { get; } = [];

        public bool IsWaiting { get; set; }

        /// <summary>True when it needs more than other marks.</summary>
        public bool IsShapeOld { get; set; }
    }
}
