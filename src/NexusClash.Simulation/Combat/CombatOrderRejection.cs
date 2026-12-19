namespace NexusClash.Simulation.Combat;

/// <summary>Why a Combat robot refused an Attack or Rearm Order.</summary>
public enum CombatOrderRejection
{
    None = 0,
    NotACombatRobot = 1,
    MatchEnded = 2,
    InvalidTarget = 3,
    FriendlyTarget = 4,
    TargetNotVisible = 5,
    TargetUnreachable = 6,
    MagazineEmpty = 7,
    MagazineFull = 8,
    NotAMunitionsFactory = 9,
    EnemyMunitionsFactory = 10,
    MunitionsFactoryUnderConstruction = 11,
    MunitionsFactoryUnreachable = 12,
    NoReachableMunitionsFactory = 13,
}
