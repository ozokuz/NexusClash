using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// The Combat robot part of a Robot view: it reads the match's <see cref="CombatState"/> for this
/// Robot and forwards Attack, Rearm, Attack-move and Auto-rearm to the match, turning refusals into
/// the UI's text. A LAN Guest's proxy is unbound and shows the state the Host sent.
/// </summary>
public sealed partial class CombatRobotLogic : Node
{
    public const string MagazineEmptyNote = "Magazine empty";

    public static float RearmInteractionReach => MatchConfigSnapshot.GetDefault().CombatRobotRearmReach;

    [Export] private Robot _robot = null!;
    [Export] private MoveToTarget _mover = null!;

    private CombatRobotState _proxyState = CombatRobotState.Idle;
    private int _proxyAmmo;
    private int _proxyCapacity;
    private string _proxyNote = string.Empty;
    private bool _proxyAutoRearm;
    private int _lastSyncedAmmo = -1;

    public event Action<CombatRobotLogic>? AmmoChanged;

    private CombatState? Bound => _robot != null && !_robot.IsNetworkProxy ? _robot.SimulationState?.Combat : null;

    private SimulationMatch? Simulation => _robot?.Simulation;

    public CombatRobotState State => Bound is CombatState combat ? (CombatRobotState)combat.Order : _proxyState;
    public int MagazineCapacity => Bound?.MagazineCapacity ?? (_proxyCapacity > 0 ? _proxyCapacity : MatchConfigSnapshot.GetDefault().CombatRobotMagazineCapacity);
    public int CurrentAmmo => Bound?.Ammo ?? _proxyAmmo;
    public bool IsMagazineFull => CurrentAmmo >= MagazineCapacity;
    public int DamagePerShot => Bound?.DamagePerShot ?? MatchConfigSnapshot.GetDefault().CombatRobotDamage;
    public float ShotInterval => Bound?.ShotInterval ?? MatchConfigSnapshot.GetDefault().CombatRobotShotInterval;
    public float WeaponRange => Bound?.WeaponRange ?? MatchConfigSnapshot.GetDefault().CombatRobotRange;
    public float ShotCooldown => Bound?.ShotCooldown ?? 0f;
    public bool AutoRearm => Bound?.AutoRearm ?? _proxyAutoRearm;

    /// <summary>The live target of its Attack Order; null with none or once the target is destroyed.</summary>
    public SideEntity? ExplicitTarget => Bound is CombatState { Target.IsLive: true } combat ? Resolve<SideEntity>(combat.Target.Id) : null;

    public SideEntity? ResumeAttackTarget => Bound is CombatState combat ? Resolve<SideEntity>(combat.ResumeTarget) : null;
    public Building? RearmFactory => Bound is CombatState combat ? Resolve<Building>(combat.RearmStation) : null;
    public string LastStatusNote => Bound is CombatState combat ? FormatStop(combat.Stop) : _proxyNote;

    /// <summary>The point this robot's Attack-move heads for; meaningful while <see cref="State"/> is <see cref="CombatRobotState.AttackMoving"/>.</summary>
    public Vector3 AttackMovePoint => Bound?.AttackMovePoint.ToGodot() ?? Vector3.Zero;

    public string ActivityLabel => State switch
    {
        CombatRobotState.Attacking => ExplicitTarget is SideEntity target ? $"Attacking {target.DisplayName}" : "Attacking",
        CombatRobotState.Rearming => "Rearming",
        CombatRobotState.WaitingForAmmo => "Waiting for Ammo",
        CombatRobotState.Moving => "Moving",
        CombatRobotState.AttackMoving => "Attack-moving",
        _ => _mover != null && _mover.IsMoving ? "Moving" : "Idle",
    };

    /// <summary>The status note shown for <paramref name="stop"/>.</summary>
    public static string FormatStop(CombatStop stop) => stop switch
    {
        CombatStop.MagazineEmpty => MagazineEmptyNote,
        CombatStop.WaitingForAmmo => "Waiting for Ammo",
        CombatStop.NoReachableMunitionsFactory => "No reachable Munitions Factory",
        CombatStop.MunitionsFactoryUnreachable => "Munitions Factory unreachable",
        _ => string.Empty,
    };

    /// <summary>The UI text for a refused Attack or Rearm Order.</summary>
    public static string FormatRejection(CombatOrderRejection rejection, bool rearm) => rejection switch
    {
        CombatOrderRejection.None => string.Empty,
        CombatOrderRejection.NotACombatRobot => rearm ? "Only Combat robots can rearm" : "Only Combat robots can attack",
        CombatOrderRejection.MatchEnded => "Match has ended",
        CombatOrderRejection.InvalidTarget => "Invalid target",
        CombatOrderRejection.FriendlyTarget => "Cannot attack friendly entity",
        CombatOrderRejection.TargetNotVisible => "Target not visible",
        CombatOrderRejection.TargetUnreachable => "Target unreachable",
        CombatOrderRejection.MagazineEmpty => MagazineEmptyNote,
        CombatOrderRejection.MagazineFull => "Magazine already full",
        CombatOrderRejection.NotAMunitionsFactory => "Not a Munitions Factory",
        CombatOrderRejection.EnemyMunitionsFactory => "Cannot rearm at enemy building",
        CombatOrderRejection.MunitionsFactoryUnderConstruction => "Munitions Factory under construction",
        CombatOrderRejection.MunitionsFactoryUnreachable => "Munitions Factory unreachable",
        CombatOrderRejection.NoReachableMunitionsFactory => "No reachable Munitions Factory",
        _ => rearm ? "Cannot rearm" : "Cannot attack target",
    };

    public bool IsAutoFiring(MatchController? match = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(this);
        return _robot != null && _robot.IsAlive && !_robot.IsNetworkProxy && _robot.IsBound
            && (controller == null || !controller.HasMatchEnded) && Simulation!.IsAutoFiring(_robot.Id);
    }

    /// <summary>Kept for the Robot's set-up: a bound Combat robot's weapon comes from the match, which starts it with an empty Magazine.</summary>
    public void Configure(MatchConfig? config)
    {
        _proxyState = CombatRobotState.Idle;
        _proxyAmmo = 0;
        _proxyCapacity = Mathf.Max(1, config?.CombatRobotMagazineCapacity ?? MatchConfigSnapshot.GetDefault().CombatRobotMagazineCapacity);
        _proxyNote = string.Empty;
        _proxyAutoRearm = false;
        AmmoChanged?.Invoke(this);
    }

    public void SetAmmoForTesting(int amount)
    {
        if (_robot != null && _robot.IsBound && !_robot.IsNetworkProxy)
        {
            Simulation!.SetAmmo(_robot.Id, amount);
            MatchController.FindFor(_robot)?.RefreshViewBetweenTicks();
        }
        else
        {
            _proxyAmmo = Mathf.Clamp(amount, 0, MagazineCapacity);
        }

        NotifyAmmo();
    }

    internal void ApplyReplicatedState(CombatRobotState replicatedState, int replicatedAmmo, int replicatedCapacity, string statusNote)
    {
        if (replicatedCapacity > 0)
        {
            _proxyCapacity = replicatedCapacity;
        }

        _proxyAmmo = Mathf.Clamp(replicatedAmmo, 0, Mathf.Max(0, _proxyCapacity));
        _proxyState = replicatedState;
        _proxyNote = statusNote ?? string.Empty;
        NotifyAmmo();
    }

    /// <summary>The Robot view redrew from the match: raises <see cref="AmmoChanged"/> when the Magazine changed.</summary>
    internal void ObserveSync() => NotifyAmmo();

    /// <summary>Runs this robot's combat alone in the match, <paramref name="deltaTime"/> long (tests and staging), then plays its events.</summary>
    public void TickCombat(float deltaTime, MatchController? match = null)
    {
        if (_robot == null || !_robot.IsAlive || _robot.IsNetworkProxy || !_robot.IsBound)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        _robot.AdoptStagedPose();
        Simulation!.TickCombat(_robot.Id, controller != null && controller.HasMatchEnded, deltaTime);
        controller?.PlayTickEvents();
        if (_robot.SimulationState is RobotState state)
        {
            _robot.SyncView(state);
        }
    }

    public void CancelOrdersForMoveOrder()
    {
        if (_robot != null && _robot.IsBound && !_robot.IsNetworkProxy)
        {
            Simulation!.CancelCombatOrders(_robot.Id);
        }
    }

    public bool TryIssueAttackOrder(SideEntity? target, out string failureReason, MatchController? match = null)
    {
        if (_robot == null || !_robot.IsAlive || !_robot.IsBound || _robot.IsNetworkProxy)
        {
            failureReason = FormatRejection(CombatOrderRejection.NotACombatRobot, rearm: false);
            return false;
        }

        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive || !target.IsInsideTree())
        {
            failureReason = FormatRejection(CombatOrderRejection.InvalidTarget, rearm: false);
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        _robot.AdoptStagedPose();
        CombatOrderRejection rejection = Simulation!.Attack(_robot.Id, new EntityId(target.NetId), controller != null && controller.HasMatchEnded);
        controller?.PlayTickEvents();
        failureReason = FormatRejection(rejection, rearm: false);
        return rejection == CombatOrderRejection.None;
    }

    public bool TryBeginRearm(MatchController? match = null)
    {
        if (_robot == null || !_robot.IsBound || _robot.IsNetworkProxy)
        {
            return false;
        }

        _robot.AdoptStagedPose();
        bool started = Simulation!.BeginRearm(_robot.Id);
        (match ?? MatchController.FindFor(this))?.PlayTickEvents();
        return started;
    }

    public bool TryIssueRearmOrder(Building? targetFactory, out string failureReason, MatchController? match = null)
    {
        if (_robot == null || !_robot.IsAlive || !_robot.IsBound || _robot.IsNetworkProxy)
        {
            failureReason = FormatRejection(CombatOrderRejection.NotACombatRobot, rearm: true);
            return false;
        }

        if (targetFactory != null && (!GodotObject.IsInstanceValid(targetFactory) || !targetFactory.IsAlive))
        {
            failureReason = FormatRejection(CombatOrderRejection.NotAMunitionsFactory, rearm: true);
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        _robot.AdoptStagedPose();
        EntityId station = targetFactory != null ? new EntityId(targetFactory.NetId) : EntityId.None;
        CombatOrderRejection rejection = Simulation!.Rearm(_robot.Id, station, controller != null && controller.HasMatchEnded);
        controller?.PlayTickEvents();
        NotifyAmmo();
        failureReason = FormatRejection(rejection, rearm: true);
        return rejection == CombatOrderRejection.None;
    }

    /// <summary>Starts an Attack-move to <paramref name="destination"/>; the mover is already walking there.</summary>
    public void BeginAttackMove(Vector3 destination, float stoppingDistance)
    {
        if (_robot != null && _robot.IsBound && !_robot.IsNetworkProxy)
        {
            Simulation!.BeginAttackMove(_robot.Id, destination.ToNumerics(), stoppingDistance);
        }
    }

    /// <summary>Sets Auto-rearm; only the Auto-rearm Order (and a LAN Guest's snapshot) should call this.</summary>
    internal void SetAutoRearm(bool enabled)
    {
        if (_robot != null && _robot.IsBound && !_robot.IsNetworkProxy)
        {
            Simulation!.SetAutoRearm(_robot.Id, enabled);
        }
        else
        {
            _proxyAutoRearm = enabled;
        }
    }

    private void NotifyAmmo()
    {
        int ammo = CurrentAmmo;
        if (ammo != _lastSyncedAmmo)
        {
            _lastSyncedAmmo = ammo;
            AmmoChanged?.Invoke(this);
        }
    }

    private T? Resolve<T>(EntityId id)
        where T : SideEntity
    {
        if (id.IsNone)
        {
            return null;
        }

        var controller = MatchController.FindFor(this);
        return controller != null && controller.TryGetEntityByNetId(id.Value, out SideEntity? entity) && entity is T typed
            && GodotObject.IsInstanceValid(typed) && typed.IsAlive ? typed : null;
    }
}
