using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Systems.Goods;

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
    private bool _isNetworkProxy;
    private bool _proxyIsMoving;

    public RobotType Type => _robotType;
    public bool IsNetworkProxy => _isNetworkProxy;
    public MoveToTarget? Mover => _mover;
    public WorkerBehavior? Worker => _workerBehavior;
    public CombatRobotLogic? Combat => _combatLogic;
    public float MoveSpeed => _moveSpeed;
    public int MagazineCapacity => _robotType == RobotType.CombatRobot && Combat != null ? Combat.MagazineCapacity : _magazineCapacity;
    public int CurrentAmmo => _robotType == RobotType.CombatRobot && Combat != null ? Combat.CurrentAmmo : 0;
    public float CollisionRadius => Mover?.Agent != null
        ? Mathf.Max(0.25f, Mover.Agent.Radius)
        : (_robotType == RobotType.CombatRobot ? 0.5f : 0.45f);
    public override float HealthBarHeight => _healthBarAnchor != null ? _healthBarAnchor.Position.Y : (_robotType == RobotType.CombatRobot ? 1.95f : 1.75f);
    public override float HealthBarWidth => _robotType == RobotType.CombatRobot ? 1.35f : 1.15f;

    public RobotActivity Activity
    {
        get
        {
            bool isMoving = _isNetworkProxy ? _proxyIsMoving : (Mover != null && Mover.IsMoving);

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
            if (_isNetworkProxy)
            {
                if (_robotType == RobotType.Worker && Worker != null && Worker.State != WorkerState.Idle)
                {
                    return Worker.ActivityLabel;
                }

                if (_robotType == RobotType.CombatRobot && Combat != null && Combat.State != CombatRobotState.Idle)
                {
                    return Combat.ActivityLabel;
                }

                return _proxyIsMoving ? "Moving" : "Idle";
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
        _mover?.SetSpeed(_moveSpeed);
    }

    /// <summary>
    /// Advances this Robot's healing, orders and combat by one simulation tick. The match moves
    /// every Robot afterwards, all at once, so they can steer around each other.
    /// </summary>
    public void TickSimulation(float tickSeconds, MatchController match)
    {
        if (_isNetworkProxy)
        {
            return;
        }

        _mover?.BeginTick();
        TickHqHealing(tickSeconds, match);
        TickOrderQueue(match);
        _workerBehavior?.TickWorker(tickSeconds, match);
        _combatLogic?.TickCombat(tickSeconds, match);
    }

    /// <summary>Adds this Robot, its movement and its Worker or Combat robot orders to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        AppendEntityStateHash(hasher);
        hasher.Add((int)_robotType);
        hasher.Add(_moveSpeed);
        _mover?.AppendStateHash(hasher);
        _workerBehavior?.AppendStateHash(hasher);
        _combatLogic?.AppendStateHash(hasher);
        OrderQueue.AppendStateHash(hasher);
    }

    public bool IsWithinOwnHqHealRange(MatchController? match = null)
    {
        if (!IsAlive)
        {
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null)
        {
            return false;
        }

        float healRange = controller.Config != null ? controller.Config.RobotHqHealRange : MatchConfigSnapshot.GetDefault().RobotHqHealRange;
        Vector3 pos = IsInsideTree() ? GlobalPosition : Position;
        foreach (Building ownHq in controller.GetFinishedHqs(Side))
        {
            if (ownHq.IsOperational && ownHq.GetHorizontalDistanceToEdge(pos) <= healRange + 0.001f)
            {
                return true;
            }
        }

        return false;
    }

    public bool IsIdleForHealing(MatchController? match = null)
    {
        if (!IsAlive || _isNetworkProxy)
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

    public void TickHqHealing(float deltaTime, MatchController? match = null)
    {
        if (!IsAlive || _isNetworkProxy || deltaTime <= 0f)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller != null && controller.HasMatchEnded)
        {
            return;
        }

        MatchConfig? config = controller?.Config;
        MatchConfigSnapshot? defaults = config == null ? MatchConfigSnapshot.GetDefault() : null;
        float delaySeconds = config != null ? config.RecoveryDelaySeconds : defaults!.RecoveryDelaySeconds;
        float healPerSecond = config != null ? config.RobotHqHealPerSecond : defaults!.RobotHqHealPerSecond;

        float eligibleDelta = AdvanceRecoveryTimer(deltaTime, delaySeconds);
        if (!IsDamaged || eligibleDelta <= 0f || healPerSecond <= 0f
            || !IsIdleForHealing(controller) || !IsWithinOwnHqHealRange(controller))
        {
            if (!IsDamaged || !IsIdleForHealing(controller) || !IsWithinOwnHqHealRange(controller))
            {
                ClearHealRemainder();
            }
            return;
        }

        ApplyFractionalHealing(healPerSecond * eligibleDelta);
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

        MoveToTarget? targetMover = Mover;
        if (targetMover != null)
        {
            targetMover.ConfigureAgent();
            if (config != null)
            {
                targetMover.ConfigurePriorities(config.MovingAvoidancePriority, config.IdleAvoidancePriority);
            }
            targetMover.SetSpeed(_moveSpeed);
        }
    }

    public void SetNetworkProxyMode(bool proxy)
    {
        _isNetworkProxy = proxy;
        if (!proxy)
        {
            return;
        }

        MoveToTarget? targetMover = Mover;
        if (targetMover != null)
        {
            targetMover.NavigationEnabled = false;
            targetMover.SetPhysicsProcess(false);
        }

        if (_workerBehavior != null)
        {
            _workerBehavior.SetProcess(false);
        }

        if (_combatLogic != null)
        {
            _combatLogic.SetProcess(false);
        }
    }

    public void ApplyReplicatedState(int replicatedHp, int replicatedMaxHp, bool isMoving)
    {
        _proxyIsMoving = isMoving;
        ApplyReplicatedHealth(replicatedHp, replicatedMaxHp);
    }

    public void ApplyReplicatedWorkerState(
        WorkerState workerState,
        RawResourceType cargoType,
        int cargoAmount,
        Building? assignedStation,
        bool isOneTimeDelivery = false,
        Building? assignedConstructionSite = null)
    {
        if (_robotType != RobotType.Worker || Worker == null)
        {
            return;
        }

        Worker.ApplyReplicatedState(workerState, cargoType, cargoAmount, assignedStation, isOneTimeDelivery, assignedConstructionSite);
    }

    public void ApplyReplicatedCombatState(
        CombatRobotState combatState,
        int currentAmmo,
        int magazineCapacityValue,
        string statusNote)
    {
        if (_robotType != RobotType.CombatRobot || Combat == null)
        {
            return;
        }

        if (magazineCapacityValue > 0)
        {
            _magazineCapacity = magazineCapacityValue;
        }

        Combat.ApplyReplicatedState(combatState, currentAmmo, magazineCapacityValue, statusNote);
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
        _workerBehavior?.HandleRobotDied();
        Mover?.Stop();
        if (Mover != null)
        {
            Mover.NavigationEnabled = false;
        }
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
