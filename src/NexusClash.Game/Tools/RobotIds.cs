using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// The ids of the shipped Robots, for the tool scenes and tests that stage a particular one.
/// Game code never names a Robot: it reads the definition's flags.
/// </summary>
public static class RobotIds
{
    public static readonly DefinitionId Worker = new("worker");
    public static readonly DefinitionId CombatRobot = new("combat_robot");
}
