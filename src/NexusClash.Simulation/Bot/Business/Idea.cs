using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>The ways a base can grow.</summary>
internal enum IdeaKind
{
    /// <summary>A Station, a factory, a home or something that makes Workers.</summary>
    Build,

    /// <summary>A finished building made Bigger.</summary>
    Enlarge,

    /// <summary>Another recipe for a factory.</summary>
    Switch,

    /// <summary>One more Worker from a Production building.</summary>
    Hire,

    /// <summary>The next Charter.</summary>
    Charter,
}

/// <summary>One thing a Bot in business could do for a base, and once it was worked out what it costs and brings.</summary>
/// <param name="Target">The building it is about; none for a new one.</param>
internal sealed record Idea(IdeaKind Kind, SideId Side, BuildingRecord? Building, FactoryRecipeRecord? Recipe, EntityId Target)
{
    /// <summary>The Goods it takes.</summary>
    public GoodAmounts Goods { get; init; } = [];

    /// <summary>The Credits it takes besides its Goods.</summary>
    public double Fee { get; init; }

    /// <summary>All it costs at today's prices.</summary>
    public double Cost { get; init; }

    /// <summary>The job it gives Workers to do; null when it gives none.</summary>
    public Job? Job { get; init; }

    /// <summary>What it adds a minute.</summary>
    public double Gain { get; init; }

    /// <summary>What it adds a minute for each Credit it costs.</summary>
    public double Return => Cost > 0d ? Gain / Cost : Gain;
}
