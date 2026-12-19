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
    [Export] private RobotType robotType = RobotType.Worker;
    [Export] private float moveSpeed;
    [Export] private MoveToTarget mover = null!;
    [Export] private Node3D selectionRing = null!;
    [Export] private Node3D healthBarAnchor = null!;
    [Export] private WorkerBehavior? workerBehavior;
    [Export] private CombatRobotLogic? combatLogic;
    /// <summary>Where each Side's Robot material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? sidePalette;
    [Export] private MeshInstance3D[] sideColorMeshes = [];
    [Export] public RobotDefinition? Definition { get; set; }

    private int magazineCapacity;
    private bool destructionNotified;
    private bool isNetworkProxy;
    private bool proxyIsMoving;

    public RobotType Type => robotType;
    public bool IsNetworkProxy => isNetworkProxy;
    public MoveToTarget? Mover => mover;
    public WorkerBehavior? Worker => workerBehavior;
    public CombatRobotLogic? Combat => combatLogic;
    public float MoveSpeed => moveSpeed;
    public int MagazineCapacity => robotType == RobotType.CombatRobot && Combat != null ? Combat.MagazineCapacity : magazineCapacity;
    public int CurrentAmmo => robotType == RobotType.CombatRobot && Combat != null ? Combat.CurrentAmmo : 0;
    public float CollisionRadius => Mover?.Agent != null
        ? Mathf.Max(0.25f, Mover.Agent.Radius)
        : (robotType == RobotType.CombatRobot ? 0.5f : 0.45f);
    public override float HealthBarHeight => healthBarAnchor != null ? healthBarAnchor.Position.Y : (robotType == RobotType.CombatRobot ? 1.95f : 1.75f);
    public override float HealthBarWidth => robotType == RobotType.CombatRobot ? 1.35f : 1.15f;

    public RobotActivity Activity
    {
        get
        {
            bool isMoving = isNetworkProxy ? proxyIsMoving : (Mover != null && Mover.IsMoving);

            if (robotType == RobotType.Worker && Worker != null)
            {
                RobotActivity mapped = MapWorkerActivity(Worker.State);
                if (mapped != RobotActivity.Idle)
                {
                    return mapped;
                }
            }
            else if (robotType == RobotType.CombatRobot && Combat != null)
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
            if (isNetworkProxy)
            {
                if (robotType == RobotType.Worker && Worker != null && Worker.State != WorkerState.Idle)
                {
                    return Worker.ActivityLabel;
                }

                if (robotType == RobotType.CombatRobot && Combat != null && Combat.State != CombatRobotState.Idle)
                {
                    return Combat.ActivityLabel;
                }

                return proxyIsMoving ? "Moving" : "Idle";
            }

            if (robotType == RobotType.Worker && Worker != null)
            {
                return Worker.ActivityLabel;
            }

            if (robotType == RobotType.CombatRobot && Combat != null)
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
        if (selectionRing != null)
        {
            SetSelectionIndicator(selectionRing);
        }

        base._Ready();
        if (moveSpeed <= 0f)
        {
            if (Definition != null)
            {
                moveSpeed = Definition.Speed;
            }
            else
            {
                var defaults = MatchConfigSnapshot.GetDefault();
                moveSpeed = robotType == RobotType.Worker ? defaults.WorkerSpeed : defaults.CombatRobotSpeed;
            }
        }
        mover?.SetSpeed(moveSpeed);
    }

    /// <summary>
    /// Advances this Robot's healing, orders and combat by one simulation tick. The match moves
    /// every Robot afterwards, all at once, so they can steer around each other.
    /// </summary>
    public void TickSimulation(float tickSeconds, MatchController match)
    {
        if (isNetworkProxy)
        {
            return;
        }

        mover?.BeginTick();
        TickHqHealing(tickSeconds, match);
        TickOrderQueue(match);
        workerBehavior?.TickWorker(tickSeconds, match);
        combatLogic?.TickCombat(tickSeconds, match);
    }

    /// <summary>Adds this Robot, its movement and its Worker or Combat robot orders to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        AppendEntityStateHash(hasher);
        hasher.Add((int)robotType);
        hasher.Add(moveSpeed);
        mover?.AppendStateHash(hasher);
        workerBehavior?.AppendStateHash(hasher);
        combatLogic?.AppendStateHash(hasher);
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
        if (!IsAlive || isNetworkProxy)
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

        if (robotType == RobotType.CombatRobot && Combat != null && Combat.IsAutoFiring(match))
        {
            return false;
        }

        return true;
    }

    public void TickHqHealing(float deltaTime, MatchController? match = null)
    {
        if (!IsAlive || isNetworkProxy || deltaTime <= 0f)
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
        robotType = type;
        RobotDefinition? def = Definition;
        MatchConfigSnapshot? defaults = config == null && def == null ? MatchConfigSnapshot.GetDefault() : null;

        int hp = config != null
            ? (type == RobotType.Worker ? config.WorkerMaxHp : config.CombatRobotMaxHp)
            : (def != null ? def.MaxHp : (type == RobotType.Worker ? defaults!.WorkerMaxHp : defaults!.CombatRobotMaxHp));
        float sight = config != null
            ? (type == RobotType.Worker ? config.WorkerSightRange : config.CombatRobotSightRange)
            : (def != null ? def.SightRange : (type == RobotType.Worker ? defaults!.WorkerSightRange : defaults!.CombatRobotSightRange));
        moveSpeed = config != null
            ? (type == RobotType.Worker ? config.WorkerSpeed : config.CombatRobotSpeed)
            : (def != null ? def.Speed : (type == RobotType.Worker ? defaults!.WorkerSpeed : defaults!.CombatRobotSpeed));
        magazineCapacity = type == RobotType.CombatRobot
            ? Mathf.Max(0, config != null ? config.CombatRobotMagazineCapacity : (def != null ? def.MagazineCapacity : defaults!.CombatRobotMagazineCapacity))
            : 0;
        destructionNotified = false;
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
            targetMover.SetSpeed(moveSpeed);
        }
    }

    public void SetNetworkProxyMode(bool proxy)
    {
        isNetworkProxy = proxy;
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

        if (workerBehavior != null)
        {
            workerBehavior.SetProcess(false);
        }

        if (combatLogic != null)
        {
            combatLogic.SetProcess(false);
        }
    }

    public void ApplyReplicatedState(int replicatedHp, int replicatedMaxHp, bool isMoving)
    {
        proxyIsMoving = isMoving;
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
        if (robotType != RobotType.Worker || Worker == null)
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
        if (robotType != RobotType.CombatRobot || Combat == null)
        {
            return;
        }

        if (magazineCapacityValue > 0)
        {
            magazineCapacity = magazineCapacityValue;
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
        workerBehavior?.HandleRobotDied();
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
        if (destructionNotified)
        {
            return;
        }

        destructionNotified = true;
        MatchController.FindFor(this)?.UnregisterRobot(this);
    }

    public void ApplySideMaterial(SideId ownerSide)
    {
        ApplySideMaterial((sidePalette ?? SidePaletteResource.Default).Of(ownerSide).RobotMaterial);
    }

    public void ApplySideMaterial(Material? material)
    {
        if (material == null)
        {
            return;
        }

        for (int i = 0; i < sideColorMeshes.Length; i++)
        {
            MeshInstance3D? mesh = sideColorMeshes[i];
            if (mesh != null && GodotObject.IsInstanceValid(mesh))
            {
                mesh.MaterialOverride = material;
            }
        }
    }
}
