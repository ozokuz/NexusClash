using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// Draws what lies and grows on the Map and beyond it (<see cref="LandPlan"/>), one MultiMesh for each kind and part of the Map. On the Map it makes way for whatever the
/// viewer knows to be built, laid or planted later, and comes back when that is gone, as when a Replay goes back. Under a <see cref="GroundMark"/> it lies flat.
/// </summary>
public sealed partial class LandDecoration : Node3D
{
    /// <summary>How long and wide a part is that is drawn or left out as one, in metres: on the Map, and beyond it.</summary>
    private const float MapPart = 32f;
    private const float BeyondPart = 48f;

    /// <summary>How far beyond the Map something may stand and still cast a shadow, in metres. Further out they cost more than they show.</summary>
    private const float ShadowReach = 22f;

    /// <summary>How far from the camera a light of the scenery fades, in metres: about where its rocks fill no more than a few pixels.</summary>
    private const float LightFade = 60f;

    /// <summary>How long and wide the squares are that pieces are looked up by, in metres.</summary>
    private const float Bucket = 6f;

    /// <summary>How high something is while a mark lies over it, for its own height: lower than any mark.</summary>
    private const float Pressed = 0.05f;

    /// <summary>How much room a building keeps round it, so that nobody has to walk through a bush to its door.</summary>
    private const float BuildingClearance = 0.4f;

    private readonly List<LandPiece> _pieces = [];
    private readonly List<(MultiMesh Batch, int Number)> _drawnBy = [];
    private readonly List<int> _covers = [];
    private readonly List<int> _marks = [];
    private readonly Dictionary<Vector2I, List<int>> _near = [];
    private readonly List<MultiMesh> _onMap = [];
    private readonly List<OmniLight3D> _lights = [];
    private HashSet<TakenGround> _taken = [];
    private HashSet<TakenGround> _marked = [];
    private List<IReadOnlyList<TakenGround>> _markedBy = [];
    private int _seen;
    private RoadsView? _roads;
    private float _longestReach;
    private MatchController? _match;
    private GameSettings? _settings;

    /// <summary>What stands on the Map now, without what made way.</summary>
    public IEnumerable<LandPiece> Shown => _pieces.Where((_, i) => _covers[i] == 0);

    /// <summary>What of it lies flat now, as a mark shows over it.</summary>
    public IEnumerable<LandPiece> Flattened => _pieces.Where((_, i) => _covers[i] == 0 && _marks[i] > 0);

    /// <param name="hqSize">How large the ground of an HQ is.</param>
    public static LandDecoration Create(GeneratedMap map, LandLook look, LandShape shape, Material? material, Vector2 hqSize)
    {
        LandDecoration decoration = new() { Name = "LandDecoration" };
        using LandPieces pieces = new(look, material);
        decoration.PutOnMap(LandPlan.Decorate(map, look, hqSize), pieces);
        List<LandPiece> beyond = LandPlan.Surround(map, look, shape, pieces.HeightOf);
        decoration.AddBatches(beyond, BeyondPart, pieces, (_, _, _) => { });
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

    /// <summary>Leaves some of what lies on the Map out where drawing it costs too much. Which ones is luck, so that it gets thinner everywhere alike.</summary>
    private void ApplyQuality()
    {
        bool isLow = _settings?.Quality.Value == QualityPreset.Low;
        float share = isLow ? 0.4f : 1f;
        foreach (MultiMesh batch in _onMap)
        {
            batch.VisibleInstanceCount = share >= 1f ? -1 : Mathf.CeilToInt(batch.InstanceCount * share);
        }

        foreach (OmniLight3D light in _lights)
        {
            light.Visible = !isLow;
        }
    }

    private void PutOnMap(List<LandPiece> plan, LandPieces meshes)
    {
        AddBatches(plan, MapPart, meshes, (piece, batch, number) =>
        {
            Vector2I bucket = BucketOf(piece.Position.X, piece.Position.Z);
            if (!_near.TryGetValue(bucket, out List<int>? here))
            {
                _near[bucket] = here = [];
            }

            here.Add(_pieces.Count);
            _pieces.Add(piece);
            _drawnBy.Add((batch, number));
            _covers.Add(0);
            _marks.Add(0);
            _longestReach = Mathf.Max(_longestReach, piece.Reach);
            if (number == 0)
            {
                _onMap.Add(batch);
            }
        });
    }

    private void AddBatches(List<LandPiece> plan, float part, LandPieces meshes, Action<LandPiece, MultiMesh, int> added)
    {
        foreach (IGrouping<(LandPieceDefinition Definition, bool CastsShadow, int X, int Z), LandPiece> group in plan.GroupBy(piece => (piece.Definition, CastsShadow: piece.Definition.CastsShadow && piece.Distance < ShadowReach, X: Mathf.FloorToInt(piece.Position.X / part), Z: Mathf.FloorToInt(piece.Position.Z / part))))
        {
            LandPiece[] pieces = [.. group];
            LandPieceDefinition definition = group.Key.Definition;
            // The nearer the batch's own place is to what it draws, the better it is sorted and left out.
            Vector3 middle = new((group.Key.X + 0.5f) * part, 0f, (group.Key.Z + 0.5f) * part);
            MultiMesh batch = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes.MeshOf(definition), InstanceCount = pieces.Length };
            for (int i = 0; i < pieces.Length; i++)
            {
                batch.SetInstanceTransform(i, PlaceOf(pieces[i]).Translated(-middle));
                added(pieces[i], batch, i);
            }

            AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch,
                Position = middle,
                CastShadow = group.Key.CastsShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    /// <summary>Lights the rocks round what glows near the Map: one light for all that stand within its reach, and no shadows.</summary>
    private void AddLights(List<LandPiece> beyond)
    {
        foreach (LandPiece piece in beyond.Where(piece => piece.Definition.LightEnergy > 0f && piece.Distance < ShadowReach).OrderByDescending(piece => piece.Scale))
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
            yield return Ground(deposit.Position, Vector2.One * LandPlan.DepositSize);
        }

        foreach (GladeView glade in view.Glades?.All ?? [])
        {
            yield return Ground(glade.Position, glade.Size.ToGodot());
        }

        if (view.Market?.Exchange is { } exchange)
        {
            yield return Ground(exchange.Position, exchange.Footprint.ToGodot());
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
        Vector2 reach = (ground.Size * 0.5f) + (Vector2.One * _longestReach);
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
        (MultiMesh batch, int number) = _drawnBy[i];
        LandPiece piece = _pieces[i];
        Vector3 middle = new((Mathf.Floor(piece.Position.X / MapPart) + 0.5f) * MapPart, 0f, (Mathf.Floor(piece.Position.Z / MapPart) + 0.5f) * MapPart);
        Transform3D place = PlaceOf(piece);
        place.Basis = _covers[i] > 0 ? Basis.FromScale(Vector3.Zero) : _marks[i] > 0 ? Basis.FromScale(new Vector3(1f, Pressed, 1f)) * place.Basis : place.Basis;
        batch.SetInstanceTransform(number, place.Translated(-middle));
    }

    private static Vector2I BucketOf(float x, float z) => new(Mathf.FloorToInt(x / Bucket), Mathf.FloorToInt(z / Bucket));
}
