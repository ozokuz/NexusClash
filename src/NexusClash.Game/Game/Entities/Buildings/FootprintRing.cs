using Godot;
using NexusClash.App;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Lays bays of one model in a row round a footprint of any size, such as scaffolding or walls, all in one draw. A bay is authored along x with its
/// front to +Z, which faces outward here, and stretches a little so that a whole number of them fits each side.
/// </summary>
public sealed partial class FootprintRing : MultiMeshInstance3D
{
    /// <summary>At most this share of a side is the inset, so that something is left of a small footprint.</summary>
    private const float MostInset = 0.2f;

    [Export] private PackedScene _bay = null!;

    /// <summary>The mesh of the bay that this draws.</summary>
    [Export] private string _part = "Body";
    [Export] private float _bayLength = 1f;

    /// <summary>How far inside the edge of the footprint the bays stand.</summary>
    [Export] private float _inset = 0.1f;
    [Export] private int _levels = 1;
    [Export] private float _levelHeight = 1.6f;

    /// <summary>The size of the rectangle on which the bays stand round <paramref name="footprint"/>.</summary>
    public Vector2 SizeOn(Vector2 footprint) => 2f * new Vector2(HalfOf(footprint.X), HalfOf(footprint.Y));

    /// <summary>Stands the bays round <paramref name="footprint"/>.</summary>
    public void Lay(Vector2 footprint)
    {
        Vector2 half = SizeOn(footprint) * 0.5f;
        int alongX = BaysOn(half.X);
        int alongZ = BaysOn(half.Y);
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = ModelMeshes.Of(_bay, _part),
            InstanceCount = 2 * (alongX + alongZ) * _levels,
        };
        int at = 0;
        for (int side = 0; side < 4; side++)
        {
            bool isAlongX = side % 2 == 0;
            int bays = isAlongX ? alongX : alongZ;
            float length = 2f * (isAlongX ? half.X : half.Y) / bays;
            float outward = isAlongX ? half.Y : half.X;
            var turn = new Basis(Vector3.Up, side * Mathf.Pi / 2f);
            Basis stretched = turn * Basis.FromScale(new Vector3(length / _bayLength, 1f, 1f));
            for (int bay = 0; bay < bays; bay++)
            {
                Vector3 place = turn * new Vector3((bay + 0.5f - (bays * 0.5f)) * length, 0f, outward);
                for (int level = 0; level < _levels; level++)
                {
                    Multimesh.SetInstanceTransform(at++, new Transform3D(stretched, place + (Vector3.Up * (level * _levelHeight))));
                }
            }
        }
    }

    private float HalfOf(float side) => (side * 0.5f) - Mathf.Min(_inset, side * MostInset);

    private int BaysOn(float half) => Mathf.Max(1, Mathf.RoundToInt(2f * half / _bayLength));
}
