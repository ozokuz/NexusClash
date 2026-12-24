using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// The Combat robot part of a Robot view: it reads the Robot's Order, Magazine and targets from the
/// local viewer's match view (<see cref="RobotDetail"/>) on a Host, a Guest and in a Replay alike,
/// and turns refusals of Attack, Rearm, Attack-move and Auto-rearm into the UI's text.
/// </summary>
public sealed partial class CombatRobotLogic : Node
{
    public const string MagazineEmptyNote = "Magazine empty";

    public static float RearmInteractionReach => Robot.GetDefinition(RobotType.CombatRobot).InteractionReach;

    [Export] private Robot _robot = null!;
    [Export] private MoveToTarget _mover = null!;

    private int _unboundCapacity;
    private int _lastSyncedAmmo = -1;

    public event Action<CombatRobotLogic>? AmmoChanged;

    /// <summary>The Combat robot as the match view shows it; null outside a match or to another Team.</summary>
    private RobotDetail? Shown => _robot?.ShownDetail is { CombatOrder: not null } detail ? detail : null;

    public CombatRobotState State => Shown?.CombatOrder is CombatOrder order ? (CombatRobotState)order : CombatRobotState.Idle;
    public int MagazineCapacity => Shown is { MagazineCapacity: > 0 } detail
        ? detail.MagazineCapacity
        : (_unboundCapacity > 0 ? _unboundCapacity : Robot.GetDefinition(RobotType.CombatRobot).MagazineCapacity);
    public int CurrentAmmo => Shown?.Ammo ?? 0;
    public bool AutoRearm => Shown?.AutoRearm ?? false;

    /// <summary>The live target of its Attack Order the viewer sees; null with none, once the target is destroyed, or out of sight.</summary>
    public SideEntity? ExplicitTarget => Shown is RobotDetail detail ? Resolve<SideEntity>(detail.Targets.Attack) : null;

    public Building? RearmFactory => Shown is RobotDetail detail ? Resolve<Building>(detail.Targets.RearmStation) : null;
    public string LastStatusNote => Shown is RobotDetail detail ? FormatStop(detail.Stop, WeaponGood) : string.Empty;

    /// <summary>The point this robot's Attack-move heads for, from its route; meaningful while <see cref="State"/> is <see cref="CombatRobotState.AttackMoving"/>.</summary>
    public Vector3 AttackMovePoint => Shown?.Route?.Current is RoutePoint { Kind: MatchOrderKind.AttackMove } point
        ? point.Point.ToGodot()
        : Vector3.Zero;

    public string ActivityLabel => State switch
    {
        CombatRobotState.Attacking => ExplicitTarget is SideEntity target ? $"Attacking {target.DisplayName}" : "Attacking",
        CombatRobotState.Rearming => "Rearming",
        CombatRobotState.WaitingForAmmo => FormatWaiting(WeaponGood),
        CombatRobotState.Moving => "Moving",
        CombatRobotState.AttackMoving => "Attack-moving",
        _ => _mover != null && _mover.IsMoving ? "Moving" : "Idle",
    };

    /// <summary>The Good its weapon fires.</summary>
    public DefinitionId? WeaponGood => AuthoredGoods.ToOptionalId(Robot.GetDefinition(RobotType.CombatRobot).WeaponGood);

    /// <summary>"Waiting for Ammo": what a Robot that Rearms with <paramref name="weaponGood"/> waits for.</summary>
    public static string FormatWaiting(DefinitionId? weaponGood) =>
        weaponGood is { } good ? $"Waiting for {GoodCatalog.GetDisplayName(good)}" : "Waiting to Rearm";

    /// <summary>The status note shown for <paramref name="stop"/> of a Robot whose weapon fires <paramref name="weaponGood"/>.</summary>
    public static string FormatStop(CombatStop stop, DefinitionId? weaponGood) => stop switch
    {
        CombatStop.MagazineEmpty => MagazineEmptyNote,
        CombatStop.WaitingForAmmo => FormatWaiting(weaponGood),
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

    /// <summary>Kept for the Robot's set-up: a Combat robot's Magazine comes from the match view; this sizes it outside a match.</summary>
    public void Configure(MatchConfig? config)
    {
        _unboundCapacity = Mathf.Max(1, config?.CombatRobotMagazineCapacity ?? Robot.GetDefinition(RobotType.CombatRobot).MagazineCapacity);
        AmmoChanged?.Invoke(this);
    }

    /// <summary>The Robot view redrew from the match: raises <see cref="AmmoChanged"/> when the Magazine changed.</summary>
    internal void ObserveSync() => NotifyAmmo();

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
        return controller != null && controller.TryGetEntity(id, out SideEntity? entity) && entity is T typed
            && GodotObject.IsInstanceValid(typed) && typed.IsAlive ? typed : null;
    }
}
