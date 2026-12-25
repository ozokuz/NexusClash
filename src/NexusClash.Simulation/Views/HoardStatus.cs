using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>The ids in the Rule state of a Hoard (<see cref="HoardRecord.Rule"/>); a Faction's texts for them are authored under these.</summary>
public static class HoardStatus
{
    /// <summary>The one state there is, at every level. Public.</summary>
    public static readonly DefinitionId Hoard = new("hoard");

    /// <summary>The level, out of the highest.</summary>
    public static readonly DefinitionId Level = new("level");

    /// <summary>What the Hoard comes to, out of what the next level takes, or the highest once there. Private.</summary>
    public static readonly DefinitionId Stored = new("stored");
}
