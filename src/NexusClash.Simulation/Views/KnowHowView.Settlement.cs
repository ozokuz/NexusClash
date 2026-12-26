namespace NexusClash.Simulation.Views;

/// <summary>What people who live, fight and trade in new ways hang on a building for all to see.</summary>
public sealed partial record KnowHowView
{
    /// <summary>The number of the step on the sign of its Side's rations; null without a sign.</summary>
    public int? Rations { get; init; }
}
