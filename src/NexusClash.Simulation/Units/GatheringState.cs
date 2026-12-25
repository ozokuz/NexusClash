using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// The gathering part of a Unit that can gather: its Order (gathering for a Resource Station or a
/// one-off cargo delivery), its cargo and timers. Every other entity is named by id;
/// <see cref="Match"/> runs it each tick.
/// </summary>
public sealed class GatheringState
{
    private GatheringPhase _phase;
    private EntityId _station;
    private EntityId _stationAfterUnload;
    private EntityId _deposit;
    private EntityId _pile;
    private Vector3 _pileGround;
    private DefinitionId? _cargoType;
    private int _cargoAmount;
    private bool _oneTimeDelivery;
    private float _gatherUnitTimer;
    private float _unloadTimer;

    public GatheringPhase Phase { get => _phase; internal set => _phase = value; }

    /// <summary>The Resource Station it gathers for or delivers to.</summary>
    public EntityId Station { get => _station; internal set => _station = value; }

    /// <summary>The Station it is assigned to once its current cargo is unloaded elsewhere.</summary>
    public EntityId StationAfterUnload { get => _stationAfterUnload; internal set => _stationAfterUnload = value; }

    public EntityId Deposit { get => _deposit; internal set => _deposit = value; }

    /// <summary>The Pile it carries off, trip by trip; none when it works a Station or delivers once. The Pile may be gone already.</summary>
    public EntityId Pile { get => _pile; internal set => _pile = value; }

    /// <summary>Where that Pile lies or lay: it looks for the next one from here.</summary>
    internal Vector3 PileGround { get => _pileGround; set => _pileGround = value; }

    /// <summary>The Raw resource it carries, or carried last; null before its first cargo.</summary>
    public DefinitionId? CargoType { get => _cargoType; internal set => _cargoType = value; }
    public int CargoAmount { get => _cargoAmount; internal set => _cargoAmount = value; }
    public bool HasCargo => _cargoAmount > 0;
    public bool IsOneTimeDelivery { get => _oneTimeDelivery; internal set => _oneTimeDelivery = value; }
    internal float GatherUnitTimer { get => _gatherUnitTimer; set => _gatherUnitTimer = value; }
    internal float UnloadTimer { get => _unloadTimer; set => _unloadTimer = value; }

    /// <summary>True while it works a Station (Assign to Station), an Order that never ends by itself.</summary>
    public bool IsOnLoopingOrder => (!_station.IsNone && !_oneTimeDelivery && _pile.IsNone) || !_stationAfterUnload.IsNone;

    internal void Walk(IStateWalker walker)
    {
        int phase = (int)_phase;
        walker.Walk(ref phase);
        _phase = (GatheringPhase)phase;
        WalkId(walker, ref _station);
        WalkId(walker, ref _stationAfterUnload);
        WalkId(walker, ref _deposit);
        WalkId(walker, ref _pile);
        walker.Walk(ref _pileGround);
        walker.Walk(ref _cargoType);
        walker.Walk(ref _cargoAmount);
        walker.Walk(ref _oneTimeDelivery);
        walker.Walk(ref _gatherUnitTimer);
        walker.Walk(ref _unloadTimer);
    }

    private static void WalkId(IStateWalker walker, ref EntityId id)
    {
        int value = id.Value;
        walker.Walk(ref value);
        id = new EntityId(value);
    }
}
