using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Entities.Units;

/// <summary>
/// The Combat unit part of a Unit view: it reads the Unit's Order, Magazine and targets from the
/// local viewer's match view (<see cref="UnitDetail"/>) on a Host, a Guest and in a Replay alike,
/// and words why it stopped.
/// </summary>
public sealed partial class CombatUnitLogic : Node
{
    public const string MagazineEmptyNote = "Magazine empty";

    [Export] private Unit _unit = null!;
    [Export] private MoveToTarget _mover = null!;

    private int _lastSyncedAmmo = -1;

    public event Action<CombatUnitLogic>? AmmoChanged;

    /// <summary>The Combat unit as the match view shows it; null outside a match or to another Team.</summary>
    private UnitDetail? Shown => _unit?.ShownDetail is { CombatOrder: not null } detail ? detail : null;

    public CombatUnitState State => Shown?.CombatOrder is CombatOrder order ? (CombatUnitState)order : CombatUnitState.Idle;
    public int MagazineCapacity => Shown is { MagazineCapacity: > 0 } detail
        ? detail.MagazineCapacity
        : Mathf.Max(1, _unit?.Definition?.MagazineCapacity ?? 0);
    public int CurrentAmmo => Shown?.Ammo ?? 0;
    public bool AutoRearm => Shown?.AutoRearm ?? false;

    public Building? RearmFactory => Shown is UnitDetail detail ? Resolve<Building>(detail.Targets.RearmStation) : null;
    public string LastStatusNote => Shown is UnitDetail detail ? FormatStop(detail.Stop, WeaponGood, RearmBuildingName, MatchController.FindFor(this)?.Config?.Goods) : string.Empty;

    /// <summary>The point this unit's Attack-move heads for, from its route; meaningful while <see cref="State"/> is <see cref="CombatUnitState.AttackMoving"/>.</summary>
    public Vector3 AttackMovePoint => Shown?.Route?.Current is RoutePoint { Kind: MatchOrderKind.AttackMove } point
        ? point.Point.ToGodot()
        : Vector3.Zero;

    /// <summary>The Good its weapon fires.</summary>
    public DefinitionId? WeaponGood => AuthoredGoods.ToOptionalId(_unit?.Definition?.WeaponGood ?? string.Empty);

    /// <summary>The name of the building of its Faction where it Rearms; null outside a match or when there is none.</summary>
    public string? RearmBuildingName => _unit == null ? null : MatchController.FindFor(this)?.Config?.GetRearmBuildingName(_unit.Side, WeaponGood);

    /// <summary>"Waiting for Ammo": what a Unit that Rearms with <paramref name="weaponGood"/> waits for, named as in <paramref name="goods"/> (the shipped ones when null).</summary>
    public static string FormatWaiting(DefinitionId? weaponGood, MatchGoods? goods = null) =>
        weaponGood is { } good ? $"Waiting for {(goods ?? MatchGoods.Shipped).GetDisplayName(good)}" : "Waiting to Rearm";

    /// <summary>The status note shown for <paramref name="stop"/> of a Unit whose weapon fires <paramref name="weaponGood"/> and that Rearms at a <paramref name="rearmBuilding"/>.</summary>
    public static string FormatStop(CombatStop stop, DefinitionId? weaponGood, string? rearmBuilding, MatchGoods? goods = null) => stop switch
    {
        CombatStop.MagazineEmpty => MagazineEmptyNote,
        CombatStop.WaitingForAmmo => FormatWaiting(weaponGood, goods),
        CombatStop.NoReachableMunitionsFactory => $"No reachable {rearmBuilding ?? OrderRejectionText.UnnamedRearmBuilding}",
        CombatStop.MunitionsFactoryUnreachable => $"{rearmBuilding ?? "Building"} unreachable",
        _ => string.Empty,
    };

    /// <summary>The Unit got its definition, which sizes the Magazine outside a match: raises <see cref="AmmoChanged"/>.</summary>
    public void Configure() => AmmoChanged?.Invoke(this);

    /// <summary>The Unit view redrew from the match, where its Team knows <paramref name="detail"/> of it: raises <see cref="AmmoChanged"/> when the Magazine changed.</summary>
    internal void ObserveSync(UnitDetail? detail)
    {
        int ammo = detail is { CombatOrder: not null, Ammo: int left } ? left : 0;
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
