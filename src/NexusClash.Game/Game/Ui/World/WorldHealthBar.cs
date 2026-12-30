using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>
/// Lightweight world-space health bar rendered over visible Units, Buildings, and Construction sites
/// that the player's <see cref="HealthBarRule"/> asks for. Authored in world_health_bar.tscn and instanced at
/// each entity's HealthBarAnchor.
/// </summary>
public sealed partial class WorldHealthBar : Node3D
{
    public const string ScenePath = "res://Game/Ui/World/world_health_bar.tscn";

    [Export] private Node3D _barRoot = null!;
    [Export] private MeshInstance3D _backgroundMesh = null!;
    [Export] private MeshInstance3D _fillMesh = null!;
    [Export] private StandardMaterial3D _fillHighMaterial = null!;
    [Export] private StandardMaterial3D _fillMidMaterial = null!;
    [Export] private StandardMaterial3D _fillLowMaterial = null!;
    [Export] private float _barHeight = 0.16f;
    [Export] private float _borderPadding = 0.05f;

    private GameSettings? _settings;
    private SideEntity? _entity;
    private float _barWidth = 1.3f;
    private bool _isVisible;

    public new bool IsVisible => _isVisible;

    /// <summary>Instantiates the authored world_health_bar.tscn under <paramref name="parent"/>.</summary>
    public static WorldHealthBar Create(Node parent, string name = "WorldHealthBar")
    {
        WorldHealthBar bar = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorldHealthBar>();
        bar.Name = name;
        parent.AddChild(bar);
        return bar;
    }

    public void BindEntity(SideEntity owner)
    {
        _entity = owner;
    }

    public bool OwnsNode(Node? node)
    {
        return _barRoot != null && node != null && (node == _barRoot || _barRoot.IsAncestorOf(node));
    }

    public override void _EnterTree() => _settings = GameSettings.From(this);

    public override void _Ready()
    {
        UiTheme.Paint((StandardMaterial3D)_backgroundMesh.MaterialOverride, "world_bar_back");
        UiTheme.Paint(_fillHighMaterial, "world_bar_high");
        UiTheme.Paint(_fillMidMaterial, "world_bar_mid");
        UiTheme.Paint(_fillLowMaterial, "world_bar_low");
        ResolveEntity();
        Refresh();
    }

    public override void _Process(double delta)
    {
        SideEntity? owner = ResolveEntity();
        bool shouldShow = ShouldBeVisible(owner);
        if (shouldShow != _isVisible)
        {
            Refresh();
        }

        if (!_isVisible || _barRoot == null || !IsInsideTree())
        {
            return;
        }

        Camera3D? cam = GetViewport()?.GetCamera3D();
        if (cam != null && GodotObject.IsInstanceValid(cam))
        {
            _barRoot.GlobalBasis = cam.GlobalBasis;
        }
    }

    public void Refresh()
    {
        SideEntity? owner = ResolveEntity();
        bool shouldShow = ShouldBeVisible(owner);
        _isVisible = shouldShow;

        if (!shouldShow || owner == null)
        {
            if (_barRoot != null && GodotObject.IsInstanceValid(_barRoot))
            {
                _barRoot.Visible = false;
            }
            return;
        }

        if (_barRoot == null || !GodotObject.IsInstanceValid(_barRoot))
        {
            return;
        }

        _barWidth = Mathf.Max(0.9f, owner.HealthBarWidth);
        _barRoot.Visible = true;
        _barRoot.Position = GetParent() == owner
            ? new Vector3(0f, owner.HealthBarHeight, 0f)
            : Vector3.Zero;

        if (_backgroundMesh != null && GodotObject.IsInstanceValid(_backgroundMesh))
        {
            _backgroundMesh.Position = Vector3.Zero;
            _backgroundMesh.Scale = new Vector3(_barWidth + _borderPadding * 2f, _barHeight + _borderPadding * 2f, 1f);
        }

        float fraction = owner.HealthFraction;
        float fillWidth = Mathf.Max(0.01f, _barWidth * fraction);
        if (_fillMesh != null && GodotObject.IsInstanceValid(_fillMesh))
        {
            _fillMesh.Scale = new Vector3(fillWidth, _barHeight, 1f);
            _fillMesh.Position = new Vector3((fillWidth - _barWidth) * 0.5f, 0f, 0.01f);
            _fillMesh.MaterialOverride = GetFillMaterial(fraction);
        }
    }

    private SideEntity? ResolveEntity()
    {
        if (_entity != null && GodotObject.IsInstanceValid(_entity))
        {
            return _entity;
        }

        Node? current = GetParent();
        while (current != null)
        {
            if (current is SideEntity owner)
            {
                _entity = owner;
                return _entity;
            }
            current = current.GetParent();
        }

        return null;
    }

    /// <summary>Whether <paramref name="settings"/> ask for a bar over <paramref name="owner"/>, once it is in sight.</summary>
    public static bool IsAskedFor(SideEntity owner, GameSettings? settings) => settings?.HealthBars.Value switch
    {
        HealthBarRule.Always => true,
        HealthBarRule.WhenSelected => owner.IsSelected,
        _ => owner.IsSelected || owner.IsDamaged
    };

    private bool ShouldBeVisible(SideEntity? owner)
    {
        return owner != null
            && GodotObject.IsInstanceValid(owner)
            && owner.IsAlive
            && owner.IsVisibleToPlayer
            && IsAskedFor(owner, _settings)
            && owner.Visible;
    }

    private StandardMaterial3D GetFillMaterial(float fraction)
    {
        if (fraction > 0.55f)
        {
            return _fillHighMaterial;
        }

        if (fraction > 0.25f)
        {
            return _fillMidMaterial;
        }

        return _fillLowMaterial;
    }
}
