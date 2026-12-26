namespace NexusClash.Simulation.Power;

/// <summary>Which buildings a network feeds first when it has too little power. The order is that of the numbers; saved and sent as one.</summary>
public enum PowerCircuit : byte
{
    /// <summary>Fed first.</summary>
    Vital = 0,

    /// <summary>Fed from what Vital leaves.</summary>
    Work = 1,

    /// <summary>The first to go dark.</summary>
    Rest = 2,
}
