namespace NexusClash.Simulation.Orders;

/// <summary>What a <see cref="MatchOrder"/> tells its Side's Robots or buildings to do. Stored in Replays and sent over LAN: append only.</summary>
public enum MatchOrderKind : byte
{
    Move = 1,
    AssignWorker = 2,
    Build = 3,
    DeliverCargo = 4,
    Attack = 5,
    Rearm = 6,
    PlaceBuilding = 7,
    EnqueueRobot = 8,
    CancelWaitingRobot = 9,
    PauseRobotFactory = 10,
    PauseAutomaticFactory = 11,
    Surrender = 12,
    Deconstruct = 13,
    CancelDeconstruct = 14,
    Demolish = 15,
    AttackMove = 16,
    SetAutoRearm = 17,
}

/// <summary>
/// Where in the simulation an order was applied (ADR 0009): between ticks (a player's or a Guest's
/// order) or in a tick's Bot step (a Bot's order). Stored in Replays: append only.
/// </summary>
public enum MatchOrderPhase : byte
{
    BetweenTicks = 0,
    Bots = 1,
}
