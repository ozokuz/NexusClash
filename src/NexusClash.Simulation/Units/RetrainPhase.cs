namespace NexusClash.Simulation.Units;

/// <summary>Where a Unit is in its Retrain Order.</summary>
public enum RetrainPhase
{
    /// <summary>On its way to the building.</summary>
    Moving = 0,

    /// <summary>At the building, until a place is free and its Side can pay.</summary>
    Waiting = 1,

    /// <summary>Inside, paid for: it comes out with its new job.</summary>
    Training = 2,
}
