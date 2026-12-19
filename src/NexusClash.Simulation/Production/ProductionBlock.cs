namespace NexusClash.Simulation.Production;

/// <summary>Why a factory's next Robot or cycle cannot start.</summary>
public enum ProductionBlock
{
    /// <summary>Nothing holds it up (or there is nothing to start).</summary>
    None = 0,

    /// <summary>The factory is still a Construction site.</summary>
    UnderConstruction = 1,

    /// <summary>The Side cannot pay the cost; the factory lists the Goods missing.</summary>
    MissingGoods = 2,

    /// <summary>The Side's live Robots and builds in progress already fill its Robot cap.</summary>
    RobotCap = 3,
}
