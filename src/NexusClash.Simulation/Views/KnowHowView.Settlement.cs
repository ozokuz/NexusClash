namespace NexusClash.Simulation.Views;

/// <summary>What people who live, fight and trade in new ways hang on a building for all to see.</summary>
public sealed partial record KnowHowView
{
    /// <summary>The number of the step on the sign of its Side's rations; null without a sign.</summary>
    public int? Rations { get; init; }

    /// <summary>How many places the cellar under it has, dug or not yet; 0 without one.</summary>
    public int CellarPlaces { get; init; }

    /// <summary>For how much longer people dig it, in seconds; 0 once it is done.</summary>
    public int DiggingSeconds { get; init; }

    /// <summary>True while the hatch is shut for a Storm: nobody gets out, even of a building that falls.</summary>
    public bool IsHatchShut { get; init; }

    /// <summary>How full a catcher is that somebody has to empty, in percent; null for any other building.</summary>
    public int? CaughtPercent { get; init; }

    /// <summary>What is in it: pieces of its Good, or power for one second.</summary>
    public int Caught { get; init; }

    /// <summary>True when any of this stands on a sign before the building.</summary>
    public bool HasSign => Rations != null;
}
