using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.World.Masses;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// Draws the Deposits of a match without a node for each: one MultiMesh for all that look alike in a part of the Map. A Deposit that isn't drawn is in none of them.
/// It also knows which Deposit a ray meets first, as none of them has a body.
/// </summary>
public sealed partial class DepositBatches : Node3D
{
    private static readonly StringName _group = "deposit_batches";

    /// <summary>How long and wide the parts of the Map are that are drawn, or left out by the camera, as one, in metres.</summary>
    private const float Part = 24f;

    /// <summary>How long and wide the squares are that a Deposit is looked up in by its place, in metres.</summary>
    private const float Square = 6f;

    /// <summary>How high and how far from its middle the largest Deposit reaches, with some room, in metres.</summary>
    private const float Tallest = 9f;
    private const float Widest = 4f;

    private readonly Dictionary<Key, Batch> _batches = [];
    private readonly Dictionary<Vector2I, List<Deposit>> _near = [];
    private readonly Dictionary<Deposit, Slot> _slots = [];
    private readonly Dictionary<Deposit, Node3D> _fallen = [];

    private readonly record struct Key(DepositShape Shape, Material? Outline, int X, int Z);

    /// <summary>Where a Deposit is drawn: the one numbered <paramref name="Number"/> of <paramref name="Batch"/>, and in <paramref name="Square"/> of the Map.</summary>
    private readonly record struct Slot(Batch Batch, int Number, Vector2I Square);

    /// <summary>Goes up whenever a Deposit is drawn, or no longer, or drawn as something else.</summary>
    public int Version { get; private set; }

    /// <summary>The Deposits that are drawn now.</summary>
    public IEnumerable<Deposit> Shown => _batches.Values.SelectMany(batch => batch.Deposits).Concat(Mass?.Standing ?? []);

    /// <summary>What draws the pieces of the Map's fill instead, when they join into one mass; null when they don't.</summary>
    public MassView? Mass { get; private set; }

    /// <summary>Leaves the pieces of the Map's fill to <paramref name="mass"/> from now on.</summary>
    public void LeaveFillTo(MassView mass)
    {
        Mass = mass;
        AddChild(mass);
    }

    /// <summary>What draws the Deposits of the world that <paramref name="node"/> is in; null when it has none.</summary>
    public static DepositBatches? FindFor(Node3D node)
    {
        System.ArgumentNullException.ThrowIfNull(node);
        World3D world = node.GetWorld3D();
        foreach (Node batches in node.GetTree().GetNodesInGroup(_group))
        {
            if (batches is DepositBatches found && found.GetWorld3D() == world)
            {
                return found;
            }
        }

        return null;
    }

    public override void _EnterTree() => AddToGroup(_group);

    /// <summary>Draws <paramref name="deposit"/> from now on, as it is and becomes.</summary>
    public void Add(Deposit deposit)
    {
        System.ArgumentNullException.ThrowIfNull(deposit);
        deposit.Batches = this;
        Show(deposit);
    }

    public void Remove(Deposit deposit)
    {
        System.ArgumentNullException.ThrowIfNull(deposit);
        deposit.Batches = null;
        if (Mass?.Remove(deposit) == true)
        {
            Version++;
        }

        TakeOut(deposit);
        if (_fallen.Remove(deposit, out Node3D? hole))
        {
            hole.QueueFree();
        }
    }

    /// <summary>The Deposit that a ray meets first, by what is drawn of it or the room at its foot, and how far away; null when it meets none within <paramref name="reach"/>.</summary>
    /// <param name="direction">Of length 1.</param>
    public (Deposit Deposit, float Distance)? FirstOn(Vector3 from, Vector3 direction, float reach)
    {
        (Deposit Deposit, float Distance)? first = Mass?.FirstOn(from, direction, reach);
        foreach (Deposit deposit in _slots.Keys)
        {
            if (DistanceTo(deposit, from, direction) is float distance && distance < (first?.Distance ?? reach))
            {
                first = (deposit, distance);
            }
        }

        return first;
    }

    /// <summary>True when something of a Deposit may stand between a Unit with its middle at <paramref name="at"/> and <paramref name="camera"/>. It is only as exact as a ball round each.</summary>
    public bool IsBehind(Vector3 at, Vector3 camera)
    {
        Vector3 direction = at.DirectionTo(camera);
        if (direction.Y <= 0f)
        {
            return false;
        }

        // Past here the line of sight is above every crown.
        Vector3 above = at + (direction * Mathf.Min(Tallest / direction.Y, at.DistanceTo(camera)));
        if (Mass?.IsBetween(at, above) == true)
        {
            return true;
        }

        Vector2I low = SquareAt(at.Min(above) - new Vector3(Widest, 0f, Widest));
        Vector2I high = SquareAt(at.Max(above) + new Vector3(Widest, 0f, Widest));
        for (int z = low.Y; z <= high.Y; z++)
        {
            for (int x = low.X; x <= high.X; x++)
            {
                if (_near.TryGetValue(new Vector2I(x, z), out List<Deposit>? here) && here.Exists(deposit => IsNear(deposit, at, direction)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Draws <paramref name="deposit"/> as it is now, or no longer.</summary>
    internal void Show(Deposit deposit)
    {
        if (Mass != null && deposit.IsPartOfFill)
        {
            if (Mass.Show(deposit))
            {
                Version++;
            }

            return;
        }

        ShowFallenIn(deposit);
        if (!deposit.IsRenderedForPlayer)
        {
            TakeOut(deposit);
            return;
        }

        Vector3 at = deposit.GlobalPosition;
        Key key = new(deposit.Shape, deposit.Mark ?? deposit.Outline, Mathf.FloorToInt(at.X / Part), Mathf.FloorToInt(at.Z / Part));
        if (_slots.TryGetValue(deposit, out Slot slot))
        {
            if (slot.Batch.Key == key && slot.Square == SquareAt(at))
            {
                slot.Batch.Place(slot.Number);
                return;
            }

            TakeOut(deposit);
        }

        if (!_batches.TryGetValue(key, out Batch? batch))
        {
            batch = new Batch(key, new Vector3((key.X + 0.5f) * Part, 0f, (key.Z + 0.5f) * Part));
            _batches[key] = batch;
            AddChild(batch.Drawn);
        }

        Vector2I square = SquareAt(at);
        _slots[deposit] = new Slot(batch, batch.Add(deposit), square);
        if (!_near.TryGetValue(square, out List<Deposit>? here))
        {
            _near[square] = here = [];
        }

        here.Add(deposit);
        Version++;
    }

    private static Vector2I SquareAt(Vector3 at) => new(Mathf.FloorToInt(at.X / Square), Mathf.FloorToInt(at.Z / Square));

    private static bool IsNear(Deposit deposit, Vector3 from, Vector3 direction)
    {
        const float UnitRadius = 0.6f;
        Aabb bounds = deposit.Shape.Bounds;
        float radius = (bounds.Size.Length() * 0.5f * deposit.Place.Basis.X.Length()) + UnitRadius;
        Vector3 offset = (deposit.Place * bounds.GetCenter()) - from;
        float along = Mathf.Max(0f, offset.Dot(direction));
        return (offset - (direction * along)).LengthSquared() <= radius * radius;
    }

    private static float? DistanceTo(Deposit deposit, Vector3 from, Vector3 direction)
    {
        // Most are nowhere near the ray, and a ball round all of it tells.
        Transform3D place = deposit.Place;
        Aabb bounds = deposit.Shape.Bounds;
        Aabb foot = deposit.Foot;
        Vector3 middle = place * bounds.GetCenter();
        float radius = Mathf.Max(bounds.Size.Length() * 0.5f * place.Basis.X.Length(), foot.GetCenter().DistanceTo(middle) + (foot.Size.Length() * 0.5f));
        Vector3 offset = middle - from;
        float along = offset.Dot(direction);
        if (along < -radius || offset.LengthSquared() - (along * along) > radius * radius)
        {
            return null;
        }

        Transform3D inverse = place.AffineInverse();
        float? drawn = deposit.Shape.Meet(inverse * from, inverse.Basis * direction);
        float? atFoot = DistanceTo(foot, from, direction);
        return drawn < atFoot || atFoot == null ? drawn : atFoot;
    }

    /// <summary>How far away a ray meets <paramref name="box"/>: where it is past the near side of it on every axis and not yet past a far one.</summary>
    private static float? DistanceTo(Aabb box, Vector3 from, Vector3 direction)
    {
        Vector3 one = (box.Position - from) / direction;
        Vector3 other = (box.End - from) / direction;
        Vector3 near = one.Min(other);
        Vector3 far = one.Max(other);
        float enters = near[(int)near.MaxAxisIndex()];
        return enters >= 0f && enters <= far[(int)far.MinAxisIndex()] ? enters : null;
    }

    private void TakeOut(Deposit deposit)
    {
        if (!_slots.Remove(deposit, out Slot slot))
        {
            return;
        }

        Version++;
        _near[slot.Square].Remove(deposit);
        if (slot.Batch.RemoveAt(slot.Number) is Deposit moved)
        {
            _slots[moved] = _slots[moved] with { Number = slot.Number };
        }

        if (slot.Batch.IsEmpty)
        {
            _batches.Remove(slot.Batch.Key);
            slot.Batch.Drawn.QueueFree();
        }
    }

    /// <summary>Leaves a hole where a pit fell in. Few ever do, so each has a node of its own.</summary>
    private void ShowFallenIn(Deposit deposit)
    {
        if (deposit.FallenIn is PackedScene hole)
        {
            if (!_fallen.TryGetValue(deposit, out Node3D? drawn))
            {
                _fallen[deposit] = drawn = hole.Instantiate<Node3D>();
                AddChild(drawn);
            }

            drawn.Position = deposit.GlobalPosition;
        }
        else if (_fallen.Remove(deposit, out Node3D? gone))
        {
            gone.QueueFree();
        }
    }

    /// <summary>Deposits that one MultiMesh draws.</summary>
    private sealed class Batch
    {
        private const int FirstRoom = 8;

        private readonly List<Deposit> _deposits = [];
        private readonly MultiMesh _mesh;
        private readonly Vector3 _middle;

        public Batch(Key key, Vector3 middle)
        {
            Key = key;
            _middle = middle;
            _mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = key.Shape.Mesh, InstanceCount = FirstRoom, VisibleInstanceCount = 0 };
            Drawn = new MultiMeshInstance3D { Multimesh = _mesh, Position = middle, MaterialOverlay = key.Outline };
        }

        public Key Key { get; }

        public MultiMeshInstance3D Drawn { get; }

        public IReadOnlyList<Deposit> Deposits => _deposits;

        public bool IsEmpty => _deposits.Count == 0;

        /// <summary>Draws <paramref name="deposit"/> too, and returns its number.</summary>
        public int Add(Deposit deposit)
        {
            int number = _deposits.Count;
            _deposits.Add(deposit);
            if (number < _mesh.InstanceCount)
            {
                Place(number);
            }
            else
            {
                // More room forgets where the others were.
                _mesh.InstanceCount *= 2;
                for (int i = 0; i < _deposits.Count; i++)
                {
                    Place(i);
                }
            }

            _mesh.VisibleInstanceCount = _deposits.Count;
            return number;
        }

        /// <summary>Draws the one numbered <paramref name="number"/> no longer, and returns the one that takes its number, if any.</summary>
        public Deposit? RemoveAt(int number)
        {
            int last = _deposits.Count - 1;
            Deposit? moved = number < last ? _deposits[last] : null;
            _deposits[number] = _deposits[last];
            _deposits.RemoveAt(last);
            _mesh.VisibleInstanceCount = last;
            if (moved != null)
            {
                Place(number);
            }

            return moved;
        }

        /// <summary>Draws the one numbered <paramref name="number"/> where it stands now.</summary>
        public void Place(int number) => _mesh.SetInstanceTransform(number, _deposits[number].Place.Translated(-_middle));
    }
}
