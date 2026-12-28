using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Parcels;
using NexusClash.Entities.Units;
using NexusClash.Entities.Units.Worker;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Ui.World;

namespace NexusClash.Entities.Units;

/// <summary>Mobile unit (Worker or Combat unit) with scene-authored visuals, navigation, and role behaviour.</summary>
public sealed partial class Unit : SideEntity
{
    [Export] private float _moveSpeed;
    [Export] private MoveToTarget _mover = null!;
    [Export] private Node3D _selectionRing = null!;
    [Export] private Node3D _healthBarAnchor = null!;
    [Export] private WorkerBehavior? _workerBehavior;
    [Export] private CombatUnitLogic? _combatLogic;
    /// <summary>Where each Side's Unit material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? _sidePalette;
    [Export] private MeshInstance3D[] _sideColorMeshes = [];
    [Export] private UnitConditionRing? _conditionRing;
    [Export] private UnitConditionIcons? _conditionIcons;
    /// <summary>What a Hero that can stand as a wall shows round it while it does.</summary>
    [Export] private Node3D? _wall;

    /// <summary>Its look with empty hands and, for a Unit that steals, the one it has while it carries what it stole.</summary>
    [Export] private Node3D? _model;
    [Export] private Node3D? _modelWithSack;
    /// <summary>What grows while a Hero makes the Unit larger, and to how many times its size.</summary>
    [Export] private Node3D? _visuals;
    [Export] private float _enlargedScale = 1.35f;
    [Export] public UnitDefinition? Definition { get; set; }

    private int _magazineCapacity;
    private bool _destructionNotified;
    private bool _isRemoteView;

    /// <summary>The Unit's definition id; none before it has a definition.</summary>
    public DefinitionId Type => Definition?.DefinitionId ?? default;

    /// <summary>True when fighting, or helping those who fight, is its main job; false for a Hero.</summary>
    public bool IsCombatUnit => Definition is { IsCombatUnit: true };

    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => Definition is { HasMagazine: true };

    /// <summary>True when it can Rearm: it has a Magazine to fill, or in a mode with Packs one with food.</summary>
    public bool CanRearm => ShownDetail?.CanRearm ?? HasMagazine;

    /// <summary>The match config this view was set up with (<see cref="ConfigureUnit"/>); null before.</summary>
    public MatchConfig? Config { get; private set; }
    /// <summary>Whether this node shows a LAN Guest's view of a Host Unit rather than a Unit of a local match.</summary>
    public bool IsRemoteView => _isRemoteView;
    public MoveToTarget? Mover => _mover;
    public UnitConditionRing? ConditionRing => _conditionRing;

    /// <summary>What is drawn of it itself, without the rings round it and the bar over it.</summary>
    public IEnumerable<Node3D> BodyParts =>
        _visuals?.GetChildren().OfType<Node3D>().Where(part => part != _selectionRing && part != _willMoveRing && part != _healthBarAnchor && part != _conditionRing) ?? [];

    /// <summary>The middle of it as it is drawn now, between two ticks.</summary>
    public Vector3 DrawnMiddle => (_visuals ?? this).GlobalPosition + (Vector3.Up * HealthBarHeight * 0.5f);
    public bool IsWallShown => _wall is { Visible: true };
    public bool IsSackShown => _modelWithSack is { Visible: true } && _model is { Visible: false };
    public bool IsShownEnlarged => _visuals != null && _visuals.Scale.Y > 1f;

    /// <summary>What it carries from store to store; null on one that never did.</summary>
    public CarriedLoad? CarriedLoad { get; private set; }

    /// <summary>What is left in its battery; null for a Unit that never had little left.</summary>
    public WorldBatteryBar? BatteryBar { get; private set; }
    public WorkerBehavior? Worker => _workerBehavior;
    public CombatUnitLogic? Combat => _combatLogic;
    public float MoveSpeed => _moveSpeed;
    public int MagazineCapacity => Combat != null ? Combat.MagazineCapacity : _magazineCapacity;
    public int CurrentAmmo => Combat != null ? Combat.CurrentAmmo : 0;
    public float CollisionRadius => Mathf.Max(0.25f, Mover?.Radius ?? 0f);
    public float MoveSpeedOrDefault => _moveSpeed;
    public override float HealthBarHeight => _healthBarAnchor != null ? _healthBarAnchor.Position.Y * (_visuals?.Scale.Y ?? 1f) : (Combat != null ? 1.06f : 1.167f);
    public override float HealthBarWidth => Combat != null ? 1.35f : 1.15f;

    public static Unit SpawnFromDefinition(
        UnitDefinition definition,
        SideId side,
        Vector3 worldPosition,
        float yawRadians,
        MatchConfig config,
        Node parent)
    {
        if (definition.Scene == null)
        {
            throw new InvalidOperationException($"UnitDefinition '{definition.DisplayName}' ({definition.Id}) has no Scene assigned.");
        }

        Unit unit = definition.Scene.Instantiate<Unit>();
        unit.Name = $"{side}_{definition.Id}";
        unit.Position = worldPosition;
        unit.Rotation = new Vector3(0f, yawRadians, 0f);
        unit.Definition = definition;
        parent.AddChild(unit);
        unit.ConfigureUnit(side, definition, config);
        return unit;
    }

    /// <summary>The look of a <paramref name="definition"/> in the colour of <paramref name="side"/> and nothing else of it, for somebody shown inside a building.</summary>
    public static Node3D MakeFigure(UnitDefinition definition, SideId side)
    {
        Unit unit = definition.Scene!.Instantiate<Unit>();
        unit.ApplySideMaterial(side);
        unit._healthBarAnchor.Free();
        Node3D figure = unit._visuals!;
        figure.GetParent().RemoveChild(figure);
        figure.Owner = null;
        unit.Free();
        return figure;
    }

    public override void _Ready()
    {
        if (_selectionRing != null)
        {
            SetSelectionIndicator(_selectionRing);
        }

        base._Ready();
        if (_moveSpeed <= 0f && Definition != null)
        {
            _moveSpeed = Definition.Speed;
        }
    }

    public void ConfigureUnit(SideId ownerSide, UnitDefinition definition, MatchConfig config)
    {
        Definition = definition;
        Config = config;
        PaceRecord? pace = config?.Pace?.ToRecord();
        _moveSpeed = definition.Speed * (pace?.Speed ?? 1f);
        _playedHp = pace?.HpOf(definition.MaxHp) ?? definition.MaxHp;
        _magazineCapacity = Mathf.Max(0, definition.MagazineCapacity);
        _destructionNotified = false;

        ApplySideMaterial(ownerSide);
        InitializeEntity(ownerSide, definition.DisplayName, _playedHp, definition.SightRange);
        Combat?.Configure();
    }

    /// <summary>
    /// Makes this node a LAN Guest's view of the Host's Unit: no match runs behind it, so it
    /// shows its health from <paramref name="view"/>; everything else it reads from the Guest's
    /// match view like any Unit view.
    /// </summary>
    internal void ShowView(UnitView view)
    {
        if (!_isRemoteView)
        {
            _isRemoteView = true;
            _workerBehavior?.SetProcess(false);
            _combatLogic?.SetProcess(false);
        }

        ShowHealth(view.Hp, view.MaxHp);
        ShowConditions(view.Conditions);
        ShowSizeAndFlight(view);
        ShowLoad(view.Load?.Good);
        if (view.Detail is UnitDetail detail && detail.MagazineCapacity > 0)
        {
            _magazineCapacity = detail.MagazineCapacity;
        }

        _combatLogic?.ObserveSync(view.Detail);
    }

    /// <summary>Shows what is done to the Unit now: the ring round it, the icons over it, its size, the wall a Hero stands as and the sack a thief carries.</summary>
    private void ShowConditions(UnitConditionFlags conditions)
    {
        _conditionRing?.Show(conditions);
        _conditionIcons?.Show(conditions);
        if (_visuals != null)
        {
            float size = conditions.HasFlag(UnitConditionFlags.Enlarged) ? _enlargedScale : 1f;
            if (_mover != null)
            {
                _mover.DrawnSize = size;
            }

            Vector3 scale = Vector3.One * size;
            if (!_visuals.Scale.IsEqualApprox(scale))
            {
                _visuals.Scale = scale;
            }
        }

        if (_wall != null)
        {
            _wall.Visible = conditions.HasFlag(UnitConditionFlags.Wall);
        }

        if (_model != null && _modelWithSack != null)
        {
            _modelWithSack.Visible = conditions.HasFlag(UnitConditionFlags.CarriesStolenGoods);
            _model.Visible = !_modelWithSack.Visible;
        }
    }

    /// <summary>Puts a parcel of <paramref name="good"/> in its hands, or empties them. A Unit that never carried has no node for it.</summary>
    private void ShowLoad(DefinitionId? good)
    {
        if (good != null || CarriedLoad != null)
        {
            CarriedLoad ??= CarriedLoad.Create(_visuals ?? this);
            CarriedLoad.Show(good, Config?.Goods ?? MatchGoods.Shipped);
        }
    }

    /// <summary>Shows what is left in its battery once that is little. A Unit without one, or whose battery the viewer may not know, has no node for it.</summary>
    private void ShowBattery(BatteryView? battery)
    {
        if (BatteryBar != null || WorldBatteryBar.IsWorthShowing(battery))
        {
            BatteryBar ??= WorldBatteryBar.Create(_healthBarAnchor ?? this, HealthBarWidth);
            BatteryBar.Show(battery);
        }
    }

    /// <summary>The same for the air it carries. Nobody has both: machines need none.</summary>
    private void ShowAir(AirView air)
    {
        if (BatteryBar != null || WorldBatteryBar.IsWorthShowing(air))
        {
            BatteryBar ??= WorldBatteryBar.Create(_healthBarAnchor ?? this, HealthBarWidth);
            BatteryBar.Show(air);
        }
    }

    public override Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        Vector3 delta = fromWorldPosition - center;
        delta.Y = 0f;
        float radius = CollisionRadius;
        float distSqr = delta.LengthSquared();
        if (distSqr <= radius * radius || distSqr < 0.00001f)
        {
            return new Vector3(fromWorldPosition.X, center.Y, fromWorldPosition.Z);
        }

        Vector3 dir = delta / Mathf.Sqrt(distSqr);
        return new Vector3(center.X + dir.X * radius, center.Y, center.Z + dir.Z * radius);
    }

    protected override void OnBeforeDeath()
    {
        NotifyDestroyedOnce();
    }

    protected override void OnDeath()
    {
        QueueFree();
    }

    public override void _ExitTree()
    {
        NotifyDestroyedOnce();
    }

    private void NotifyDestroyedOnce()
    {
        if (_destructionNotified)
        {
            return;
        }

        _destructionNotified = true;
        MatchController.FindFor(this)?.UnregisterUnit(this);
    }

    public void ApplySideMaterial(SideId ownerSide)
    {
        ApplySideMaterial((_sidePalette ?? SidePaletteResource.Default).Of(ownerSide).UnitMaterial);
    }

    public void ApplySideMaterial(Material? material)
    {
        if (material == null)
        {
            return;
        }

        for (int i = 0; i < _sideColorMeshes.Length; i++)
        {
            MeshInstance3D? mesh = _sideColorMeshes[i];
            if (mesh != null && GodotObject.IsInstanceValid(mesh))
            {
                mesh.MaterialOverride = material;
            }
        }
    }
}
