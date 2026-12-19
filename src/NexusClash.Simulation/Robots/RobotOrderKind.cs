namespace NexusClash.Simulation.Robots;

/// <summary>The kinds of Order a Robot can hold in its queue; the numbers match the game's recorded order kinds.</summary>
public enum RobotOrderKind : byte
{
    Move = 1,
    AssignWorker = 2,
    Build = 3,
    DeliverCargo = 4,
    Attack = 5,
    Rearm = 6,
    AttackMove = 16,
}
