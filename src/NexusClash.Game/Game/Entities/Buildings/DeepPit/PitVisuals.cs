using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.DeepPit;

/// <summary>
/// A Deep Pit winds its cage up and down while people dig, shows how many props are left on the pile beside it, and what it digs in the heap in front. When nothing holds the roof up,
/// the pile is gone and the whole of it shakes.
/// </summary>
public sealed partial class PitVisuals : KnowHowVisuals
{
    /// <summary>How far the cage goes, from the bottom of what is seen of the shaft to the top.</summary>
    private const float CageWay = 0.7f;

    [Export] private Node3D _whole = null!;
    [Export] private Node3D _wheel = null!;
    [Export] private Node3D _cage = null!;
    [Export] private Node3D _planks = null!;
    [Export] private Node3D _ore = null!;
    [Export] private StandardMaterial3D _tint = null!;

    /// <summary>How long the cage takes up and down, in seconds.</summary>
    [Export] private float _windSeconds = 6f;

    /// <summary>With this many props or more the pile is as high as it gets.</summary>
    [Export] private int _fullPile = 6;

    /// <summary>How far the whole of it shakes, in metres.</summary>
    [Export] private float _shake = 0.035f;

    private float _time;
    private bool _isTinted;

    public bool IsShaking { get; private set; }
    public bool IsWinding { get; private set; }
    public bool HasProps => _planks.Visible;

    public override void _Process(double delta)
    {
        if (!IsWinding && !IsShaking)
        {
            return;
        }

        _time += (float)delta;
        if (IsWinding)
        {
            float turn = Mathf.Tau * _time / _windSeconds;
            _cage.Position = _cage.Position with { Y = CageWay * (0.5f - (0.5f * Mathf.Cos(turn))) };
            _wheel.Rotation = new Vector3(Mathf.Sin(turn) * Mathf.Pi, 0f, 0f);
        }

        _whole.Position = IsShaking ? new Vector3(Mathf.Sin(_time * 47f), 0f, Mathf.Sin(_time * 61f)) * _shake : Vector3.Zero;
    }

    protected override void Show(BuildingView building)
    {
        bool isShaking = building.KnowHow?.SecondsToFallIn != null;
        if (IsShaking && !isShaking)
        {
            _whole.Position = Vector3.Zero;
        }

        IsShaking = isShaking;

        // A rival isn't told whether anybody digs, but sees the props go.
        IsWinding = building.Detail is BuildingDetail detail ? detail.AutomaticFactory is { IsProducing: true } : !isShaking;
        int props = building.StoreFor(StoreRole.InTray)?.Held.Total ?? 0;
        _planks.Visible = props > 0;
        _planks.Scale = new Vector3(1f, Mathf.Clamp(props / (float)_fullPile, 0.25f, 1f), 1f);
        if (!_isTinted && GoodUnder(building) is GoodDefinition good)
        {
            _isTinted = true;
            var tint = (StandardMaterial3D)_tint.Duplicate();
            tint.AlbedoColor = good.BarColor;
            foreach (Node3D part in new[] { _ore, _cage })
            {
                if (part.FindChild("Goods", owned: false) is MeshInstance3D goods)
                {
                    goods.MaterialOverride = tint;
                }
            }
        }
    }

    private GoodDefinition? GoodUnder(BuildingView building)
    {
        Deposit? under = Match?.Deposits.FirstOrDefault(deposit =>
            Mathf.Abs(deposit.GlobalPosition.X - building.Position.X) <= building.Footprint.X * 0.5f && Mathf.Abs(deposit.GlobalPosition.Z - building.Position.Z) <= building.Footprint.Y * 0.5f);
        return under == null ? null : Match!.Config.Goods.Find(under.Good);
    }
}
