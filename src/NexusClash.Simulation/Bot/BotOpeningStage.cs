namespace NexusClash.Simulation.Bot;

/// <summary>Sequential milestones of the Bot's opening build order.</summary>
public enum BotOpeningStage
{
    WoodStation = 0,
    OreStation = 1,
    MetalFactory = 2,
    CrystalStation = 3,
    RobotFactory = 4,
    MunitionsFactory = 5,
    Complete = 6
}
