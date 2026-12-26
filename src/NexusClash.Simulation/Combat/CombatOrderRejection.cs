namespace NexusClash.Simulation.Combat;

/// <summary>Why a Unit refused an Attack or Rearm Order.</summary>
public enum CombatOrderRejection
{
    None = 0,

    /// <summary>Attack: the Unit is dead or has no weapon.</summary>
    CannotAttack = 1,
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

    /// <summary>Rearm: the Unit is dead or has no Magazine.</summary>
    CannotRearm = 14,

    /// <summary>Attack: a challenge lets it attack only its opponent.</summary>
    Challenged = 15,

    /// <summary>Attack: the Hero drums, and can't attack until it stops.</summary>
    Drumming = 16,

    /// <summary>Rearm: nothing more fits into its Magazine and its Pack.</summary>
    PackFull = 17,

    /// <summary>Rearm: no building it can reach has what it lacks.</summary>
    NoSupplyInReach = 18,

    /// <summary>Rearm: the building has nothing it lacks.</summary>
    NoSupplyThere = 19,
}
