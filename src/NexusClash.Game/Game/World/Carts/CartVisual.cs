using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Carts;

/// <summary>
/// One Cart, authored in cart_visual.tscn: whole or with a broken wheel, its load in the colour of the Good, and its lantern, which is lit
/// while it stands in line. It is drawn on its way from one view to the next.
/// </summary>
public sealed partial class CartVisual : Node3D
{
    /// <summary>A Cart that is further away than this in the next view didn't drive there.</summary>
    private const float LongestStep = 4f;

    /// <summary>Carts with the same Good share a material, so the renderer draws them together.</summary>
    private static readonly Dictionary<Color, StandardMaterial3D> _tints = [];

    [Export] private Node3D _whole = null!;
    [Export] private Node3D _broken = null!;
    [Export] private Node3D _brokenSign = null!;

    /// <summary>Flies on a Cart of a line that sends convoys.</summary>
    [Export] private Node3D _pennant = null!;
    [Export] private Node3D _beast = null!;

    /// <summary>Hangs on a Cart that somebody took, until it is home.</summary>
    [Export] private Node3D _hook = null!;
    [Export] private StandardMaterial3D _tint = null!;
    [Export] private Material _darkLamp = null!;

    private SideId? _shownSide;
    private ParcelKind? _shownLoad;
    private Color _shownColor;
    private Vector3 _from;
    private Vector3 _to;
    private float _fromYaw;
    private float _toYaw;
    private float _span = 1f;
    private float _elapsed;

    /// <summary>False while it stands still: moving a node moves all its parts, and a Cart has many.</summary>
    private bool _isUnderWay;

    /// <summary>The Cart it draws.</summary>
    public EntityId Id { get; private set; }

    public CartView? View { get; private set; }

    /// <summary>True while its lantern is lit.</summary>
    public bool IsLit { get; private set; } = true;

    /// <summary>Takes up the Cart of the newest view, which came <paramref name="seconds"/> after the last; <paramref name="load"/> is what is known of the Good on it.</summary>
    public void ShowView(CartView cart, GoodDefinition? load, float seconds)
    {
        bool isNew = View == null;
        (Id, View) = (cart.Id, cart);
        Vector3 to = cart.Position.ToGodot();
        bool jumps = isNew || Position.DistanceTo(to) > LongestStep || seconds <= 0f;
        (_from, _fromYaw) = jumps ? (to, cart.Yaw) : (Position, Rotation.Y);
        (_to, _toYaw) = (to, cart.Yaw);
        _isUnderWay = !jumps && (_from != _to || _fromYaw != _toYaw);
        (_span, _elapsed) = (Mathf.Max(seconds, 0.001f), 0f);
        if (jumps)
        {
            Place(1f);
        }

        _whole.Visible = !cart.IsBroken;
        _broken.Visible = cart.IsBroken;
        _brokenSign.Visible = cart.IsBroken;
        _pennant.Visible = cart.IsInConvoy && !cart.IsBroken;
        _beast.Visible = cart.HasBeast;
        _hook.Visible = cart.IsTaken && !cart.IsBroken;
        if (_shownSide != cart.Side)
        {
            _shownSide = cart.Side;
            Material? colour = SidePaletteResource.Default.Of(cart.Side).BuildingMaterial;
            foreach (Node part in FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false))
            {
                ((MeshInstance3D)part).MaterialOverride = colour;
            }
        }

        ShowLoad(cart.Load == null ? null : load?.Parcel ?? ParcelKind.Crate, load?.BarColor ?? Colors.White);
        if (IsLit != cart.IsWaiting || isNew)
        {
            IsLit = cart.IsWaiting;
            foreach (Node3D body in new[] { _whole, _broken })
            {
                if (body.FindChild("Lamp", recursive: true, owned: false) is MeshInstance3D lamp)
                {
                    lamp.MaterialOverride = IsLit ? null : _darkLamp;
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_isUnderWay && _elapsed < _span)
        {
            _elapsed += (float)delta;
            Place(Mathf.Clamp(_elapsed / _span, 0f, 1f));
        }
    }

    private void Place(float share)
    {
        Position = _from.Lerp(_to, share);
        Rotation = new Vector3(0f, Mathf.LerpAngle(_fromYaw, _toYaw, share), 0f);
    }

    private void ShowLoad(ParcelKind? kind, Color color)
    {
        if (kind == _shownLoad && color == _shownColor)
        {
            return;
        }

        (_shownLoad, _shownColor) = (kind, color);
        string shown = kind switch
        {
            null => string.Empty,
            ParcelKind.Crate or ParcelKind.Paper or ParcelKind.Sample => "Crates",
            ParcelKind.Sack => "Sacks",
            ParcelKind.Barrel => "Barrels",
            _ => kind.Value.ToString(),
        };
        foreach (Node3D body in new[] { _whole, _broken })
        {
            foreach (Node child in body.FindChild("Load", owned: false).GetChildren())
            {
                if (child is not Node3D load)
                {
                    continue;
                }

                load.Visible = load.Name == shown;
                if (load.Visible && load.FindChild("Goods", recursive: true, owned: false) is MeshInstance3D goods)
                {
                    goods.MaterialOverride = TintOf(color);
                }
            }
        }
    }

    private StandardMaterial3D TintOf(Color color)
    {
        if (!_tints.TryGetValue(color, out StandardMaterial3D? tint))
        {
            tint = (StandardMaterial3D)_tint.Duplicate();
            tint.AlbedoColor = color;
            _tints.Add(color, tint);
        }

        return tint;
    }
}
