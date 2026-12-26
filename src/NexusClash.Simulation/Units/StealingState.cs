using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>Where a Unit is in its Order to steal, or to bring home what it stole.</summary>
public enum StealingPhase
{
    Idle = 0,
    MovingToBuilding = 1,

    /// <summary>Until fewer Units rob the building.</summary>
    WaitingForTurn = 2,

    /// <summary>Beside the building, until it has been there long enough unhurt and there is something to take.</summary>
    Robbing = 3,
    CarryingHome = 4,

    /// <summary>On its way to a Cart it is to take (<see cref="TakeCarts"/>).</summary>
    MovingToTake = 5,

    /// <summary>Beside that Cart and holding it up, until it has done so for long enough unhurt.</summary>
    Taking = 6,
}

/// <summary>Goods a Unit stole and carries: they go back to <paramref name="Victim"/> when it dies.</summary>
public readonly record struct StolenGoods(DefinitionId Good, int Amount, SideId Victim);

/// <summary>A Unit's Order to steal: the building it robs, where it brings the Goods, and how long it has been at it.</summary>
public sealed class StealingState
{
    private int _phase;
    private int _building;
    private int _home;
    private float _seconds;

    public StealingPhase Phase { get => (StealingPhase)_phase; internal set => _phase = (int)value; }

    /// <summary>The building it robs; none when it only brings home what it carries.</summary>
    public EntityId Building { get => new(_building); internal set => _building = value.Value; }

    /// <summary>The building of its own Side it brings the Goods to; none while it has found none.</summary>
    public EntityId Home { get => new(_home); internal set => _home = value.Value; }

    /// <summary>How long it has robbed the building without being hit.</summary>
    public float Seconds { get => _seconds; internal set => _seconds = value; }

    public bool IsUnderWay => Phase != StealingPhase.Idle;

    /// <summary>Drops the Order; what it carries stays with it.</summary>
    internal void End()
    {
        Phase = StealingPhase.Idle;
        Building = EntityId.None;
        Home = EntityId.None;
        Seconds = 0f;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _phase);
        walker.Walk(ref _building);
        walker.Walk(ref _home);
        walker.Walk(ref _seconds);
    }
}
