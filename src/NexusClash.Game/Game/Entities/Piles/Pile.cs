using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Entities.Piles;

/// <summary>The view of one Pile: a heap that shrinks as Workers carry it off, in its Good's colour unless the Good has a scene of its own (<see cref="GoodDefinition.PileScene"/>).</summary>
public sealed partial class Pile : Node3D
{
    [Export] private Node3D _heap = null!;
    [Export] private StaticBody3D _hitBody = null!;
    /// <summary>The meshes that take the Good's colour.</summary>
    [Export] private MeshInstance3D[] _tinted = [];
    /// <summary>The amount a heap of scale 1 holds.</summary>
    [Export] private float _fullAmount = 24f;
    [Export] private float _smallestScale = 0.6f;
    [Export] private float _largestScale = 1.4f;

    public EntityId Id { get; private set; }
    public DefinitionId Good { get; private set; }
    public int Amount { get; private set; }
    public float SecondsLeft { get; private set; }

    /// <summary>What a click on the Pile hits.</summary>
    public StaticBody3D HitBody => _hitBody;

    /// <summary>How quickly it closes up to where it lies while it rolls: the share of the way left in a second, as an exponent.</summary>
    private const float RollSharpness = 12f;

    private Vector3 _place;

    public override void _Process(double delta) => Position = Position.Lerp(_place, 1f - Mathf.Exp(-RollSharpness * (float)delta));

    /// <summary>Makes this node the view of <paramref name="view"/>'s Pile, which holds <paramref name="good"/>.</summary>
    public void Begin(GroundPileView view, GoodDefinition? good)
    {
        Id = view.Id;
        Good = view.Good;
        Position = view.Position.ToGodot();
        // The same heap always lies the same way, whoever looks.
        _heap.Rotation = new Vector3(0f, view.Id.Value * 2.4f, 0f);
        if (good != null)
        {
            foreach (MeshInstance3D mesh in _tinted)
            {
                mesh.MaterialOverride = new StandardMaterial3D { AlbedoColor = good.BarColor, Roughness = 0.85f };
            }
        }

        ShowView(view);
    }

    public void ShowView(GroundPileView view)
    {
        Amount = view.Amount;
        SecondsLeft = view.SecondsLeft;
        _place = view.Position.ToGodot();
        _heap.Scale = Vector3.One * Mathf.Clamp(Mathf.Sqrt(view.Amount / _fullAmount), _smallestScale, _largestScale);
    }
}
