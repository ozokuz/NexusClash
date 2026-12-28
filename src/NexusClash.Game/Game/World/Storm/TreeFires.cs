using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Storm;

/// <summary>
/// The flames round trees that burn, authored in tree_fires.tscn, where the viewer sees them. One MultiMesh draws them all, and never more than <see cref="Most"/>: those closest to
/// what the camera looks at. They come up and die down slowly and only sway in between, so nothing flickers.
/// </summary>
public sealed partial class TreeFires : MultiMeshInstance3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How long flames take to come up and to die down, in seconds.</summary>
    [Export] private float _fadeSeconds = 1.2f;

    /// <summary>How far the flames stand out from the crown, as a share of its width.</summary>
    [Export] private float _width = 1.1f;

    /// <summary>How many flames one tree has.</summary>
    [Export] private int _flames = 16;

    private readonly Dictionary<EntityId, Fire> _fires = [];
    private readonly HashSet<EntityId> _burning = [];

    private sealed class Fire
    {
        public required Transform3D Place { get; init; }
        public float Strength { get; set; }
        public bool IsOut { get; set; }
    }

    /// <summary>How many burning trees are drawn at most.</summary>
    [Export] public int Most { get; private set; } = 64;

    /// <summary>The trees with flames that aren't dying down.</summary>
    public IEnumerable<EntityId> Burning => _fires.Where(fire => !fire.Value.IsOut).Select(fire => fire.Key);

    public override void _EnterTree()
    {
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = FlamesMesh(_flames),
            InstanceCount = Most,
            VisibleInstanceCount = 0,
        };
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Show;
            _matchController.EffectsCleared += Clear;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Show;
            _matchController.EffectsCleared -= Clear;
        }
    }

    public override void _Process(double delta)
    {
        if (_fires.Count == 0)
        {
            return;
        }

        foreach ((EntityId id, Fire fire) in _fires)
        {
            fire.Strength = Mathf.MoveToward(fire.Strength, fire.IsOut ? 0f : 1f, (float)delta / _fadeSeconds);
            if (fire.IsOut && fire.Strength <= 0f)
            {
                _fires.Remove(id);
            }
        }

        Draw();
    }

    /// <summary>Takes in what <paramref name="view"/> shows burning.</summary>
    public void Show(MatchView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (view.Weather == null && _fires.Count == 0)
        {
            // Only a Storm lights fires.
            return;
        }

        _burning.Clear();
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit.IsBurning)
            {
                _burning.Add(deposit.Id);
            }
        }

        foreach ((EntityId id, Fire fire) in _fires)
        {
            fire.IsOut = !_burning.Contains(id);
        }

        foreach (EntityId id in _burning)
        {
            if (!_fires.ContainsKey(id) && _matchController!.TryGetDeposit(id, out Deposit? tree) && tree.IsRenderedForPlayer)
            {
                _fires.Add(id, new Fire { Place = PlaceRound(tree) });
            }
        }
    }

    private Transform3D PlaceRound(Deposit tree)
    {
        Vector3 size = (tree.Place * tree.Shape.Bounds).Size;
        float width = Mathf.Min(size.X, size.Z) * 0.5f * _width;
        return new Transform3D(Basis.FromScale(new Vector3(width, tree.DrawnHeight, width)), tree.GlobalPosition);
    }

    private void Draw()
    {
        IEnumerable<KeyValuePair<EntityId, Fire>> shown = _fires;
        if (_fires.Count > Most)
        {
            Vector3 middle = (GetViewport()?.GetCamera3D() as RtsCameraController)?.FocusPoint ?? Vector3.Zero;
            shown = _fires.OrderBy(fire => fire.Value.Place.Origin.DistanceSquaredTo(middle)).ThenBy(fire => fire.Key.Value).Take(Most);
        }

        int count = 0;
        foreach ((EntityId id, Fire fire) in shown)
        {
            Multimesh.SetInstanceTransform(count, fire.Place);
            Multimesh.SetInstanceCustomData(count, new Color(fire.Strength, id.Value * 0.618f % 1f, 0f, 0f));
            count++;
        }

        Multimesh.VisibleInstanceCount = count;
    }

    /// <summary>A Replay jumped: the next view says what burns now.</summary>
    private void Clear()
    {
        _fires.Clear();
        Multimesh.VisibleInstanceCount = 0;
    }

    /// <summary>
    /// Pointed flames with four sides each, winding round a crown one metre in radius and one metre high from its foot up. UV.x says which flame a corner belongs to and UV.y how far up in it
    /// it is; UV2 and COLOR.r hold the foot of the flame, for the shader to grow it from there.
    /// </summary>
    private static ArrayMesh FlamesMesh(int flames)
    {
        List<Vector3> corners = [];
        List<Vector2> uvs = [];
        List<Vector2> feet = [];
        List<Color> heights = [];
        List<int> triangles = [];
        for (int flame = 0; flame < flames; flame++)
        {
            float up = (flame + 0.5f) / flames;
            float turn = flame * 2.4f;
            float outward = Mathf.Lerp(0.85f, 0.15f, up * up);
            Vector3 foot = new(Mathf.Cos(turn) * outward, Mathf.Lerp(0.25f, 0.85f, up), Mathf.Sin(turn) * outward);
            float tall = 0.24f + (0.08f * (flame % 3));
            int first = corners.Count;
            Vector3[] outline = [Vector3.Zero, .. Enumerable.Range(0, 4).Select(side => new Vector3(Mathf.Cos(turn + (side * Mathf.Pi * 0.5f)) * 0.19f, tall * 0.3f, Mathf.Sin(turn + (side * Mathf.Pi * 0.5f)) * 0.19f)), new Vector3(0f, tall, 0f)];
            foreach (Vector3 corner in outline)
            {
                corners.Add(foot + corner);
                uvs.Add(new Vector2((float)flame / flames, corner.Y / tall));
                feet.Add(new Vector2(foot.X, foot.Z));
                heights.Add(new Color(foot.Y, 0f, 0f));
            }

            for (int side = 0; side < 4; side++)
            {
                (int here, int next) = (first + 1 + side, first + 1 + ((side + 1) % 4));
                triangles.AddRange([first, here, next, first + 5, next, here]);
            }
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = feet.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = heights.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
