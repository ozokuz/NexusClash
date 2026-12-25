using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Production;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The view of a Production building's Production queue. The match owns the queue: one active build at
/// a time, its Unit cap slot and cost taken when it starts, the finished Unit spawned on
/// reachable navmesh next to the factory. This node reads it from the local viewer's match view
/// (<see cref="FactoryView"/>) on a Host, a Guest and in a Replay alike; its orders are recorded
/// for Replays and go to the match.
/// </summary>
public sealed partial class ProductionBuilding : Node
{
    [Export] private Building? _building;

    public event Action<ProductionBuilding>? ProductionChanged;

    /// <summary>Raises <see cref="ProductionChanged"/> after an order or a new match view changed this factory.</summary>
    internal void NotifyProductionChanged() => ProductionChanged?.Invoke(this);

    /// <summary>A Unit this factory built joined the match (raised by the match controller).</summary>
    public event Action<ProductionBuilding, Unit>? UnitSpawned;

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The Units it makes, in production panel and hotkey order.</summary>
    public IReadOnlyList<DefinitionId> Produced => Building?.Definition is { } definition ? AuthoredIds.ToIds(definition.Produces) : [];

    /// <summary>The <see cref="Produced"/> Units <paramref name="match"/> lets it make: no Combat units when nobody can fight.</summary>
    public IReadOnlyList<DefinitionId> ProducedIn(MatchController? match) =>
        match?.Definitions is { } definitions && Building?.Definition is { } definition && new DefinitionId(definition.Id) is var id && definitions.HasBuilding(id)
            ? definitions.GetBuilding(id).Produces
            : Produced;

    /// <summary>The factory's queue as the match view shows it; null outside a match or to another Team.</summary>
    public FactoryView? Shown => Building?.ShownDetail?.ProductionBuilding;

    public bool HasActiveBuild => Shown?.Active.HasValue ?? false;
    public DefinitionId ActiveUnit => Shown?.Active ?? default;
    public float BuildDuration => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Duration : 0f;
    public float BuildElapsed => Shown is FactoryView view ? ProductionStatusText.Timing(view.Progress, view.RemainingSeconds).Elapsed : 0f;
    public float BuildProgress => HasActiveBuild ? Mathf.Clamp(Shown!.Progress, 0f, 1f) : 0f;
    public float RemainingSeconds => HasActiveBuild ? Mathf.Max(0f, Shown!.RemainingSeconds) : 0f;

    public IReadOnlyList<DefinitionId> WaitingQueue => Shown?.Waiting ?? [];

    public int WaitingCount => Shown?.Waiting.Count ?? 0;
    public UnitProductionBlockReason BlockReason => Shown is FactoryView view ? ProductionStatusText.ReasonOf(view.Block) : default;

    /// <summary>
    /// A paused Production building holds its Production queue: the active build stops
    /// advancing and no waiting entry starts. Nothing is refunded.
    /// </summary>
    public bool IsPaused => Shown?.IsPaused ?? false;

    /// <summary>
    /// Why the next queued unit cannot start ("Waiting for 3 Metal", "Unit cap
    /// reached"), worked out live from <paramref name="side"/> (the owner's side) and the Goods it holds.
    /// Null when the factory is not held up: idle, building, paused, or about to start.
    /// </summary>
    public string? GetWaitingReason(SideState? side, GoodAmounts goods, MatchConfig? config)
    {
        IReadOnlyList<DefinitionId> waiting = WaitingQueue;
        if (IsPaused || HasActiveBuild || waiting.Count == 0 || config == null || side == null)
        {
            return null;
        }

        if (!side.HasRoomFor(config.Units.Find(waiting[0])?.HalfPlaces ?? UnitRecord.WholePlace))
        {
            return "Unit cap reached";
        }

        string missing = config.Goods.FormatMissing(config.GetUnitBuildCost(waiting[0]), goods);
        return string.IsNullOrEmpty(missing) ? null : $"Waiting for {missing}";
    }

    /// <summary>Idle / Producing / Waiting / Paused, from the same live state as <see cref="GetWaitingReason"/>.</summary>
    public FactoryStatus GetStatus(SideState? side, GoodAmounts goods, MatchConfig? config)
    {
        if (IsPaused)
        {
            return FactoryStatus.Paused;
        }

        if (HasActiveBuild)
        {
            return FactoryStatus.Producing;
        }

        if (GetWaitingReason(side, goods, config) != null)
        {
            return FactoryStatus.Waiting;
        }

        return WaitingCount > 0 ? FactoryStatus.Producing : FactoryStatus.Idle;
    }

    public void SetPaused(bool paused, MatchController? match = null)
    {
        if (IsPaused == paused || !TryGetBound(match, out MatchController controller, out Building owner))
        {
            return;
        }

        controller.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseProductionBuilding, owner, paused ? 1 : 0));
    }

    /// <summary>Flips the paused state and returns the new value.</summary>
    public bool TogglePaused(MatchController? match = null)
    {
        SetPaused(!IsPaused, match);
        return IsPaused;
    }

    internal void BindToBuilding(Building? owner)
    {
        _building = owner;
    }

    public override void _Ready()
    {
        BindToBuilding(_building ?? GetParentOrNull<Building>());
    }

    public bool EnqueueUnit(DefinitionId type, MatchController? match = null) =>
        SubmitOrder(owner => MatchOrders.EnqueueUnit(owner, type), match);

    public bool RemoveWaitingEntry(int waitingIndex, MatchController? match = null) =>
        SubmitOrder(owner => MatchOrders.ForBuilding(MatchOrderKind.CancelWaitingUnit, owner, waitingIndex), match);

    private bool SubmitOrder(System.Func<Building, MatchOrder> build, MatchController? match)
    {
        if (!TryGetBound(match, out MatchController controller, out Building owner))
        {
            return false;
        }

        controller.Submit(build(owner), outcome =>
            controller.ReportRefusal(OrderRejectionText.Format(outcome, owner)));
        return true;
    }

    /// <summary>Raised by the match controller once the Unit this factory finished has its view.</summary>
    internal void NotifyUnitSpawned(Unit unit)
    {
        UnitSpawned?.Invoke(this, unit);
        ProductionChanged?.Invoke(this);
    }

    /// <summary>The match and building this factory's orders go to: on a LAN Guest too, which sends them to the Host.</summary>
    private bool TryGetBound(MatchController? match, out MatchController controller, out Building owner)
    {
        controller = match ?? MatchController.FindFor(this)!;
        owner = Building!;
        return controller != null && owner != null && !owner.Id.IsNone;
    }
}
