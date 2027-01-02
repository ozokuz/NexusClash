using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How the generator places the Clusters of one Raw resource; the Map settings say how many.</summary>
public sealed record RawResourceRules
{
    /// <summary>The Good its Deposits hold.</summary>
    public required DefinitionId Good { get; init; }

    /// <summary>How many Deposits each Cluster holds.</summary>
    public required DepositCountRange Deposits { get; init; }

    /// <summary>How far a Cluster's Deposits spread from its centre, in metres.</summary>
    public required float ClusterRadius { get; init; }

    /// <summary>
    /// True when each Side is guaranteed <see cref="MapSettings.StarterClustersPerSide"/> of its
    /// Clusters within easy reach of the HQ.
    /// </summary>
    public bool FormsStarterClusters { get; init; }

    /// <summary>How many Clusters Map settings made for another Environment get of it (<see cref="EnvironmentRecord.Fit"/>).</summary>
    public int DefaultClusters { get; init; }

    /// <summary>On which ground its Clusters lie where a clock closes some of it.</summary>
    public DepositGround Ground { get; init; }

    /// <summary>How many of its Clusters, those placed last, lie in hollows of the lowest ground there that only a Storm lays dry. They have as many Deposits as a Cluster gets.</summary>
    public int DeepClusters { get; init; }

    /// <summary>True when its Clusters go on High ground first while <see cref="MapSettings.PreferHighGround"/> is on.</summary>
    public bool PrefersHighGround { get; init; }

    /// <summary>
    /// How fast Workers fill up at its Deposits, as a share of their usual speed. 0 is a place that nobody
    /// gathers from: it is there for the buildings that stand on it (<see cref="FactoryRecipeRecord.OnDeposit"/>).
    /// </summary>
    public float GatherSpeed { get; init; } = 1f;

    /// <summary>True when its Deposits are dead here, such as petrified trees: they never grow back, even if the Good's own do.</summary>
    public bool IsLifeless { get; init; }

    /// <summary>What a new Deposit holds here before the Deposit yield Match setting; 0 for the Good's own (<see cref="GoodRecord.DepositYield"/>).</summary>
    public int Yield { get; init; }

    /// <summary>True when its Maps get a second Cluster for each one the Map settings ask for, as far as there is room for a whole set of them.</summary>
    public bool IsDoubled { get; init; }

    /// <summary>True when all its Clusters are one, as large as they are together, in the middle of the Map.</summary>
    public bool IsOneVein { get; init; }

    /// <summary>The width and depth, in cells, of the building that must fit over each of its Deposits; 0 when none stands on them.</summary>
    public int SiteCells { get; init; }
}
