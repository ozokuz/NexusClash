using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.World.Border;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// Draws what lies and grows on the Map and beyond it (<see cref="LandPlan"/>), one MultiMesh for each kind and part of the Map. On the Map it makes way for whatever the
/// viewer knows to be built, laid or planted later and for ground that closes, and comes back when that is gone, as when a Replay goes back. Under a <see cref="GroundMark"/> it lies flat.
/// </summary>
public sealed partial class LandDecoration : Node3D
{
    /// <summary>How long and wide a part is that is drawn or left out as one, in metres: on the Map, and beyond it.</summary>
    private const float MapPart = 32f;
    private const float BeyondPart = 24f;

    /// <summary>
    /// How far beyond the Map something may stand and still cast a shadow, in metres: at Low and Medium quality, enough for the edge of the Map, and at High.
    /// Further out they cost more than they show.
    /// </summary>
    private static readonly float[] _shadowReaches = [10f, 22f];

    /// <summary>The belt of all that casts no shadow, wherever it stands.</summary>
    private const int LowBelt = -1;

    /// <summary>How far from the camera a light of the scenery fades, in metres: about where its rocks fill no more than a few pixels.</summary>
    private const float LightFade = 60f;

    /// <summary>How long and wide the squares are that pieces are looked up by, in metres.</summary>
    private const float Bucket = 6f;

    /// <summary>How high something is while a mark lies over it, for its own height: lower than any mark.</summary>
    private const float Pressed = 0.05f;

    /// <summary>How much room a building keeps round it, so that nobody has to walk through a bush to its door.</summary>
    private const float BuildingClearance = 0.4f;

    private readonly List<LandPiece> _pieces = [];
    private readonly List<Slot> _drawnBy = [];
    private readonly List<int> _covers = [];
    private readonly List<int> _marks = [];
    private readonly Dictionary<Vector2I, List<int>> _near = [];
    private readonly List<MultiMesh> _onMap = [];
    private readonly List<(MultiMeshInstance3D Drawn, int Belt)> _beyond = [];
    private readonly List<OmniLight3D> _lights = [];
    private HashSet<TakenGround> _taken = [];
    private HashSet<TakenGround> _marked = [];
    private List<IReadOnlyList<TakenGround>> _markedBy = [];
    private int _seen;
    private RoadsView? _roads;
    private float _longestReach;
    private MatchController? _match;
    private GameSettings? _settings;

    /// <summary>What draws a piece.</summary>
    /// <param name="Number">Which one of <paramref name="Batch"/> it is.</param>
    /// <param name="Middle">Where <paramref name="Batch"/> itself is.</param>
    private readonly record struct Slot(MultiMesh Batch, int Number, Vector3 Middle);

    /// <summary>What stands on the Map now, without what made way.</summary>
    public IEnumerable<LandPiece> Shown => _pieces.Where((_, i) => _covers[i] == 0);

    /// <summary>What of it lies flat now, as a mark shows over it.</summary>
    public IEnumerable<LandPiece> Flattened => _pieces.Where((_, i) => _covers[i] == 0 && _marks[i] > 0);

    /// <param name="hqSize">How large the ground of an HQ is.</param>
    /// <param name="isTaken">True where something else stands beyond the Map.</param>
    public static LandDecoration Create(GeneratedMap map, LandLook look, LandShape shape, Material? material, Vector2 hqSize, Func<Vector2, bool> isTaken)
    {
        LandDecoration decoration = new() { Name = "LandDecoration" };
        using LandPieces pieces = new(look, material);
        decoration.PutOnMap(LandPlan.Decorate(map, look, hqSize), pieces);
        List<LandPiece> beyond = LandPlan.Surround(map, look, shape, pieces.HeightOf, isTaken);
        decoration._beyond.AddRange(decoration.AddBatches(beyond, BeyondPart, pieces, (_, _) => { }));
        decoration.AddLights(beyond);
        return decoration;
    }

    public void Follow(MatchController match)
    {
        _match = match;
        _match.ViewUpdated += MakeWay;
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
        if (_match != null)
        {
            _match.ViewUpdated -= MakeWay;
            _match = null;
        }

        if (_settings != null)
        {
            _settings.Quality.Changed -= ApplyQuality;
            _settings = null;
        }
    }

    /// <summary>What a graphics quality draws of the land. All of the scenery that is high stands at every quality, or the forest or the ridge round the Map would have gaps.</summary>
    /// <param name="Decoration">The share of what lies on the Map, and of what casts no shadow beyond it.</param>
    /// <param name="ShadowBelts">How many belts of the scenery cast shadows, by <see cref="_shadowReaches"/>.</param>
    private readonly record struct Level(float Decoration, int ShadowBelts, bool HasLights)
    {
        public static Level Of(QualityPreset quality) => quality switch
        {
            QualityPreset.Low => new Level(0.35f, 1, false),
            QualityPreset.High => new Level(1f, 2, true),
            _ => new Level(0.75f, 1, false),
        };
    }

    /// <summary>Leaves out what costs too much. Which pieces of a batch go is luck, so that they get thinner everywhere alike.</summary>
    private void ApplyQuality()
    {
        var level = Level.Of(_settings!.Quality.Value);
        foreach (MultiMesh batch in _onMap)
        {
            Thin(batch, level.Decoration);
        }

        foreach ((MultiMeshInstance3D drawn, int belt) in _beyond)
        {
            if (belt == LowBelt)
            {
                Thin(drawn.Multimesh, level.Decoration);
            }
            else
            {
                drawn.CastShadow = belt < level.ShadowBelts ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }

        foreach (OmniLight3D light in _lights)
        {
            light.Visible = level.HasLights;
        }

        static void Thin(MultiMesh batch, float share) => batch.VisibleInstanceCount = Mathf.CeilToInt(batch.InstanceCount * share);
    }

    private void PutOnMap(List<LandPiece> plan, LandPieces meshes)
    {
        AddBatches(plan, MapPart, meshes, (piece, slot) =>
        {
            Vector2I bucket = BucketOf(piece.Position.X, piece.Position.Z);
            if (!_near.TryGetValue(bucket, out List<int>? here))
            {
                _near[bucket] = here = [];
            }

            here.Add(_pieces.Count);
            _pieces.Add(piece);
            _drawnBy.Add(slot);
            _covers.Add(0);
            _marks.Add(0);
            _longestReach = Mathf.Max(_longestReach, piece.Reach);
            if (slot.Number == 0)
            {
                _onMap.Add(slot.Batch);
            }
        });
    }

    /// <summary>Adds a batch for each kind, part and belt of <paramref name="plan"/>.</summary>
    private List<(MultiMeshInstance3D Drawn, int Belt)> AddBatches(List<LandPiece> plan, float part, LandPieces meshes, Action<LandPiece, Slot> added)
    {
        List<(MultiMeshInstance3D Drawn, int Belt)> batches = [];
        foreach (IGrouping<(LandPieceDefinition Definition, int Belt, int X, int Z), LandPiece> group in plan.GroupBy(piece => (piece.Definition, BeltOf(piece), X: Mathf.FloorToInt(piece.Position.X / part), Z: Mathf.FloorToInt(piece.Position.Z / part))))
        {
            // Shuffled, as those at the end are the first to go at a lower quality, and the plan has one group after another.
            LandPiece[] pieces = [.. group.Select((piece, i) => (piece, Luck: LandNoise.Hash(i, group.Key.X, group.Key.Z))).OrderBy(one => one.Luck).Select(one => one.piece)];
            // The nearer the batch's own place is to what it draws, the better it is sorted and left out.
            Vector3 middle = new((group.Key.X + 0.5f) * part, 0f, (group.Key.Z + 0.5f) * part);
            bool isBeyond = pieces[0].Distance > 0f;
            MultiMesh batch = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = isBeyond, Mesh = meshes.MeshOf(group.Key.Definition), InstanceCount = pieces.Length };
            for (int i = 0; i < pieces.Length; i++)
            {
                if (isBeyond)
                {
                    batch.SetInstanceCustomData(i, new Color(BeyondMap.FadeAt(pieces[i].Distance), 0f, 0f));
                }

                batch.SetInstanceTransform(i, PlaceOf(pieces[i]).Translated(-middle));
                added(pieces[i], new Slot(batch, i, middle));
            }

            MultiMeshInstance3D drawn = new()
            {
                Multimesh = batch,
                Position = middle,
                CastShadow = group.Key.Belt == LowBelt ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
            };
            AddChild(drawn);
            batches.Add((drawn, group.Key.Belt));
        }

        return batches;
    }

    /// <summary>Which of the belts of <see cref="_shadowReaches"/> <paramref name="piece"/> stands in, the one past them all, or <see cref="LowBelt"/>.</summary>
    private static int BeltOf(LandPiece piece) => piece.Definition.CastsShadow ? _shadowReaches.Count(reach => piece.Distance >= reach) : LowBelt;

    /// <summary>Lights the rocks round what glows near the Map: one light for all that stand within its reach, and no shadows.</summary>
    private void AddLights(List<LandPiece> beyond)
    {
        foreach (LandPiece piece in beyond.Where(piece => piece.Definition.LightEnergy > 0f && piece.Distance < _shadowReaches[^1]).OrderByDescending(piece => piece.Scale))
        {
            LandPieceDefinition definition = piece.Definition;
            Vector3 at = piece.Position + (Vector3.Up * 2f * piece.Scale);
            if (_lights.Exists(light => light.Position.DistanceTo(at) < definition.LightReach))
            {
                continue;
            }

            OmniLight3D light = new()
            {
                Position = at,
                LightColor = definition.LightColor,
                LightEnergy = definition.LightEnergy,
                OmniRange = definition.LightReach,
                LightSpecular = 0f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = LightFade,
            };
            _lights.Add(light);
            AddChild(light);
        }
    }

    private static Transform3D PlaceOf(LandPiece piece) => new(new Basis(Vector3.Up, piece.Yaw).Scaled(Vector3.One * piece.Scale), piece.Position);

    // --- Making way ---

    private void MakeWay(MatchView view)
    {
        int seen = Fingerprint(view);
        if (seen == _seen && (ReferenceEquals(view.Roads, _roads) || (_roads?.Equals(view.Roads) ?? false)))
        {
            return;
        }

        (_seen, _roads) = (seen, view.Roads);
        Change(ref _taken, [.. TakenIn(view)], _covers);
    }

    public override void _Process(double delta)
    {
        // Marks come and go between two views, and some follow the mouse.
        List<IReadOnlyList<TakenGround>> marks = [];
        foreach (Node node in GetTree().GetNodesInGroup(GroundMark.Group))
        {
            if (node is GroundMark { Ground.Count: > 0 } mark && mark.IsVisibleInTree())
            {
                marks.Add(mark.Ground);
            }
        }

        if (!marks.SequenceEqual(_markedBy))
        {
            _markedBy = marks;
            Change(ref _marked, [.. marks.SelectMany(ground => ground)], _marks);
        }
    }

    /// <summary>Counts what is new in <paramref name="after"/> in and what is gone out, in <paramref name="counts"/>.</summary>
    private void Change(ref HashSet<TakenGround> before, HashSet<TakenGround> after, List<int> counts)
    {
        foreach (TakenGround ground in after.Except(before))
        {
            Count(ground, 1, counts);
        }

        foreach (TakenGround ground in before.Except(after))
        {
            Count(ground, -1, counts);
        }

        before = after;
    }

    /// <summary>Changes whenever something of <see cref="TakenIn"/> may have, but for the roads.</summary>
    private static int Fingerprint(MatchView view)
    {
        HashCode all = new();
        foreach (BuildingView building in view.Buildings)
        {
            all.Add(building.Position);
            all.Add(building.Footprint);
        }

        foreach (DepositView deposit in view.Deposits)
        {
            if (!deposit.IsDepleted)
            {
                all.Add(deposit.Id);
            }
        }

        all.Add(view.Glades?.All.Count);
        all.Add(view.Market?.Exchange?.Id);
        all.Add(view.Market?.Landings.Count);
        all.Add(view.Events?.Grounds.Count);
        all.Add(view.Ground?.Closed);
        all.Add(view.Peoples.Count(people => people.River != null));
        return all.ToHashCode();
    }

    private IEnumerable<TakenGround> TakenIn(MatchView view)
    {
        foreach (BuildingView building in view.Buildings)
        {
            yield return Ground(building.Position, building.Footprint.ToGodot() + (Vector2.One * 2f * BuildingClearance));
        }

        foreach (DepositView deposit in view.Deposits.Where(deposit => !deposit.IsDepleted))
        {
            yield return Ground(deposit.Position, deposit.Footprint.ToGodot());
        }

        foreach (GladeView glade in view.Glades?.All ?? [])
        {
            yield return Ground(glade.Position, glade.Size.ToGodot());
        }

        if (view.Market?.Exchange is { } exchange)
        {
            yield return Ground(exchange.Position, exchange.Footprint.ToGodot());
        }

        // Everybody knows these from the start, and sees them through the Fog.
        foreach (Landing landing in view.Market?.Landings ?? [])
        {
            yield return Ground(landing.Position, landing.Footprint.ToGodot());
        }

        foreach (EventGroundView place in view.Events?.Grounds ?? [])
        {
            yield return Ground(place.Position, new Vector2(place.CellsX, place.CellsZ) * BuildGrid.CellSize);
        }

        foreach (RiverView river in view.Peoples.Select(people => people.River).OfType<RiverView>())
        {
            yield return TakenGround.Between(MapSpots.Flat(river.From), MapSpots.Flat(river.To), river.Width);
        }

        // Nothing grows on lava or on water, nor in the air where an island was.
        if (view.Ground is { Closed: > 0 } timed && _match?.Map?.Terrain is MapTerrain terrain)
        {
            for (int cell = 0; cell < terrain.CellCount; cell++)
            {
                if (terrain.MarkAt(cell) is > 0 and int mark && (timed.Closed & (1 << (mark - 1))) != 0)
                {
                    yield return Ground(terrain.CellCenter(cell), Vector2.One * MapTerrain.CellSize);
                }
            }
        }

        if (view.Roads is RoadsView roads && _match != null)
        {
            var grid = BuildGrid.For(_match.StartSettings());
            for (int z = 0; z < roads.CellsZ; z++)
            {
                for (int x = 0; x < roads.CellsX; x++)
                {
                    if (roads.At(x, z).Kind != RoadKind.None)
                    {
                        yield return Ground(grid.CellCenter(x, z), Vector2.One * BuildGrid.CellSize);
                    }
                }
            }
        }

        static TakenGround Ground(System.Numerics.Vector3 middle, Vector2 size) => new(new Vector2(middle.X, middle.Z), size);
    }

    /// <summary>Counts <paramref name="ground"/> in or out for every piece that reaches it. A piece is drawn while nothing covers it, and lies flat while a mark does.</summary>
    private void Count(TakenGround ground, int change, List<int> counts)
    {
        Vector2 reach = ground.Reach + (Vector2.One * _longestReach);
        Vector2I low = BucketOf(ground.Middle.X - reach.X, ground.Middle.Y - reach.Y);
        Vector2I high = BucketOf(ground.Middle.X + reach.X, ground.Middle.Y + reach.Y);
        for (int z = low.Y; z <= high.Y; z++)
        {
            for (int x = low.X; x <= high.X; x++)
            {
                foreach (int i in _near.GetValueOrDefault(new Vector2I(x, z)) ?? [])
                {
                    LandPiece piece = _pieces[i];
                    if (ground.DistanceTo(new Vector2(piece.Position.X, piece.Position.Z)) >= piece.Reach)
                    {
                        continue;
                    }

                    bool wasFree = counts[i] == 0;
                    counts[i] += change;
                    if (wasFree != (counts[i] == 0))
                    {
                        Draw(i);
                    }
                }
            }
        }
    }

    private void Draw(int i)
    {
        (MultiMesh batch, int number, Vector3 middle) = _drawnBy[i];
        LandPiece piece = _pieces[i];
        Transform3D place = PlaceOf(piece);
        place.Basis = _covers[i] > 0 ? Basis.FromScale(Vector3.Zero) : _marks[i] > 0 ? Basis.FromScale(new Vector3(1f, Pressed, 1f)) * place.Basis : place.Basis;
        batch.SetInstanceTransform(number, place.Translated(-middle));
    }

    private static Vector2I BucketOf(float x, float z) => new(Mathf.FloorToInt(x / Bucket), Mathf.FloorToInt(z / Bucket));
}
