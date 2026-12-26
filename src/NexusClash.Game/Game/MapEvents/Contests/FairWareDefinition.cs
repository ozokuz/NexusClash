using Godot;

namespace NexusClash.MapEvents.Contests;

/// <summary>Something the merchants of a fair trade in.</summary>
[GlobalClass]
public sealed partial class FairWareDefinition : Resource
{
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>What they pay for one, in fair tokens.</summary>
    [Export] public int Tokens { get; set; }

    /// <summary>How many one buys at once.</summary>
    [Export] public int Lot { get; set; }

    /// <summary>How many they have with them.</summary>
    [Export] public int Stock { get; set; }
}
