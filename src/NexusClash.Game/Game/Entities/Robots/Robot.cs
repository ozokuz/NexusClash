using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Robots;

/// <summary>Mobile unit (Worker or Combat robot) with scene-authored visuals, navigation, and role behaviour.</summary>
public sealed partial class Robot : SideEntity
{
    [Export] private RobotType _robotType = RobotType.Worker;
    [Export] private float _moveSpeed;
    [Export] private MoveToTarget _mover = null!;
    [Export] private Node3D _selectionRing = null!;
    [Export] private Node3D _healthBarAnchor = null!;
    [Export] private WorkerBehavior? _workerBehavior;
    [Export] private CombatRobotLogic? _combatLogic;
    /// <summary>Where each Side's Robot material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? _sidePalette;
    [Export] private MeshInstance3D[] _sideColorMeshes = [];
    [Export] public RobotDefinition? Definition { get; set; }

    private int _magazineCapacity;
    private bool _destructionNotified;
    private bool _isRemoteView;
    private bool _shownIsMoving;

    public RobotType Type => _robotType;
    /// <summary>Whether this node shows a LAN Guest's view of a Host Robot rather than a Robot of a local match.</summary>
    public bool IsRemoteView => _isRemoteView;
    public MoveToTarget? Mover => _mover;
    public WorkerBehavior? Worker => _workerBehavior;
    public CombatRobotLogic? Combat => _combatLogic;
    public float MoveSpeed => _moveSpeed;
    public int MagazineCapacity => _robotType == RobotType.CombatRobot && Combat != null ? Combat.MagazineCapacity : _magazineCapacity;
    public int CurrentAmmo => _robotType == RobotType.CombatRobot && Combat != null ? Combat.CurrentAmmo : 0;
    public float CollisionRadius => Mover != null
        ? Mathf.Max(0.25f, Mover.Radius)
        : (_robotType == RobotType.CombatRobot ? 0.5f : 0.45f);
    public float MoveSpeedOrDefault => _moveSpeed;
    public override float HealthBarHeight => _healthBarAnchor != null ? _healthBarAnchor.Position.Y : (_robotType == RobotType.CombatRobot ? 1.95f : 1.75f);
    public override float HealthBarWidth => _robotType == RobotType.CombatRobot ? 1.35f : 1.15f;

    public RobotActivity Activity
    {
        get
        {
            bool isMoving = _isRemoteView ? _shownIsMoving : (Mover != null && Mover.IsMoving);

            if (_robotType == RobotType.Worker && Worker != null)
            {
                RobotActivity mapped = MapWorkerActivity(Worker.State);
                if (mapped != RobotActivity.Idle)
                {
                    return mapped;
                }
            }
            else if (_robotType == RobotType.CombatRobot && Combat != null)
            {
                switch (Combat.State)
                {
                    case CombatRobotState.Attacking:
                        return RobotActivity.Attacking;
                    case CombatRobotState.Rearming:
                        return RobotActivity.Rearming;
                    case CombatRobotState.WaitingForAmmo:
                        return RobotActivity.WaitingForAmmo;
                    case CombatRobotState.Moving:
                        return RobotActivity.Moving;
                    case CombatRobotState.AttackMoving:
                        return isMoving ? RobotActivity.Moving : RobotActivity.Attacking;
                }
            }

            return isMoving ? RobotActivity.Moving : RobotActivity.Idle;
        }
    }

    private static RobotActivity MapWorkerActivity(WorkerState workerState)
    {
        return workerState switch
        {
            WorkerState.MovingToDeposit or WorkerState.Gathering => RobotActivity.Gathering,
            WorkerState.MovingToStation => RobotActivity.ReturningCargo,
            WorkerState.Unloading => RobotActivity.Unloading,
            WorkerState.MovingToConstructionSite or WorkerState.Building => RobotActivity.Building,
            WorkerState.Attacking => RobotActivity.Attacking,
            _ => RobotActivity.Idle
        };
    }

    public string ActivityLabel
    {
        get
        {
            if (_isRemoteView)
            {
                if (_robotType == RobotType.Worker && Worker != null && Worker.State != WorkerState.Idle)
                {
                    return Worker.ActivityLabel;
                }

                if (_robotType == RobotType.CombatRobot && Combat != null && Combat.State != CombatRobotState.Idle)
                {
                    return Combat.ActivityLabel;
                }

                return _shownIsMoving ? "Moving" : "Idle";
            }

            if (_robotType == RobotType.Worker && Worker != null)
            {
                return Worker.ActivityLabel;
            }

            if (_robotType == RobotType.CombatRobot && Combat != null)
            {
                return Combat.ActivityLabel;
            }

            return Mover != null && Mover.IsMoving ? "Moving" : "Idle";
        }
    }

    public static RobotDefinition GetDefinition(RobotType type)
    {
        return BuildingCatalog.GetRobotDefinition(type)
            ?? throw new InvalidOperationException($"Missing RobotDefinition for {type}.");
    }

    public static Robot SpawnFromDefinition(
        RobotDefinition definition,
        SideId side,
        Vector3 worldPosition,
        float yawRadians,
        MatchConfig? config,
        Node parent)
    {
        if (definition.Scene == null)
        {
            throw new InvalidOperationException($"RobotDefinition '{definition.DisplayName}' ({definition.Type}) has no Scene assigned.");
        }

        Robot robot = definition.Scene.Instantiate<Robot>();
        robot.Name = $"{side}_{definition.Type}";
        robot.Position = worldPosition;
        robot.Rotation = new Vector3(0f, yawRadians, 0f);
        robot.Definition = definition;
        parent.AddChild(robot);
        robot.ConfigureRobot(side, definition.Type, config);
        return robot;
    }

    public override void _Ready()
    {
        if (_selectionRing != null)
        {
            SetSelectionIndicator(_selectionRing);
        }

        base._Ready();
        if (_moveSpeed <= 0f)
        {
            if (Definition != null)
            {
                _moveSpeed = Definition.Speed;
            }
            else
            {
                var defaults = MatchConfigSnapshot.GetDefault();
                _moveSpeed = _robotType == RobotType.Worker ? defaults.WorkerSpeed : defaults.CombatRobotSpeed;
            }
        }
    }

    /// <summary>Adds what the view holds to the state hash; the match hashes the Robot itself.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(NetId);
        hasher.Add(_magazineCapacity);
    }

    public bool IsWithinOwnHqHealRange(MatchController? match = null)
    {
        return IsAlive && SimulationState is RobotState state && _simulation!.IsWithinOwnHqHealRange(state);
    }

    public bool IsIdleForHealing(MatchController? match = null)
    {
        if (!IsAlive || _isRemoteView)
        {
            return false;
        }

        if (Activity != RobotActivity.Idle)
        {
            return false;
        }

        if (Mover != null && Mover.IsMoving)
        {
            return false;
        }

        if (_robotType == RobotType.CombatRobot && Combat != null && Combat.IsAutoFiring(match))
        {
            return false;
        }

        return true;
    }

    /// <summary>Runs the match's HQ healing of this Robot alone, <paramref name="seconds"/> long (tests).</summary>
    public void TickHqHealing(float seconds, MatchController? match = null)
    {
        if (_simulation == null || _isRemoteView || !IsAlive || seconds <= 0f)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        bool ended = controller != null && controller.HasMatchEnded;
        AdoptStagedPose();
        _simulation.TickHealing(_id, ended, seconds);

        if (SimulationState is RobotState state)
        {
            SyncHp(state.Hp, state.MaxHp);
        }
    }

    public void ConfigureRobot(SideId ownerSide, RobotType type, MatchConfig? config)
    {
        _robotType = type;
        RobotDefinition? def = Definition;
        MatchConfigSnapshot? defaults = config == null && def == null ? MatchConfigSnapshot.GetDefault() : null;

        int hp = config != null
            ? (type == RobotType.Worker ? config.WorkerMaxHp : config.CombatRobotMaxHp)
            : (def != null ? def.MaxHp : (type == RobotType.Worker ? defaults!.WorkerMaxHp : defaults!.CombatRobotMaxHp));
        float sight = config != null
            ? (type == RobotType.Worker ? config.WorkerSightRange : config.CombatRobotSightRange)
            : (def != null ? def.SightRange : (type == RobotType.Worker ? defaults!.WorkerSightRange : defaults!.CombatRobotSightRange));
        _moveSpeed = config != null
            ? (type == RobotType.Worker ? config.WorkerSpeed : config.CombatRobotSpeed)
            : (def != null ? def.Speed : (type == RobotType.Worker ? defaults!.WorkerSpeed : defaults!.CombatRobotSpeed));
        _magazineCapacity = type == RobotType.CombatRobot
            ? Mathf.Max(0, config != null ? config.CombatRobotMagazineCapacity : (def != null ? def.MagazineCapacity : defaults!.CombatRobotMagazineCapacity))
            : 0;
        _destructionNotified = false;
        string label = def != null && !string.IsNullOrEmpty(def.DisplayName)
            ? def.DisplayName
            : BuildingCatalog.GetRobotDisplayName(type);

        ApplySideMaterial(ownerSide);
        InitializeEntity(ownerSide, label, hp, sight);

        if (type == RobotType.CombatRobot && Combat != null)
        {
            Combat.Configure(config);
        }

    }

    /// <summary>
    /// Draws this node as a LAN Guest's view of the Host's Robot: no match runs behind it, so its
    /// health, motion and, for the Guest's Team, its Order state come from <paramref name="view"/>.
    /// </summary>
    internal void ShowView(RobotView view)
    {
        if (!_isRemoteView)
        {
            _isRemoteView = true;
            _workerBehavior?.SetProcess(false);
            _combatLogic?.SetProcess(false);
        }

        _shownIsMoving = view.IsMoving;
        ShowHealth(view.Hp, view.MaxHp);
        if (view.Detail is not RobotDetail detail)
        {
            return;
        }

        if (_robotType == RobotType.Worker)
        {
            Worker?.ShowView(detail);
        }
        else if (_robotType == RobotType.CombatRobot && Combat != null)
        {
            if (detail.MagazineCapacity > 0)
            {
                _magazineCapacity = detail.MagazineCapacity;
            }

            Combat.ShowView(detail);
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
        MatchController.FindFor(this)?.UnregisterRobot(this);
    }

    public void ApplySideMaterial(SideId ownerSide)
    {
        ApplySideMaterial((_sidePalette ?? SidePaletteResource.Default).Of(ownerSide).RobotMaterial);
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
