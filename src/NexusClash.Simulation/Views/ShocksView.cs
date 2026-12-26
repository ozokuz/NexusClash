using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>What goes on with the shocks of the world, as far as the viewer knows.</summary>
/// <param name="Forecast">The shock that is coming; null when the viewer has no forecast.</param>
/// <param name="Current">The shock that is on; null while none is.</param>
public sealed record ShocksView(ForecastView? Forecast, ShockView? Current);

/// <summary>A shock that is coming.</summary>
/// <param name="HitsInSeconds">How long until it does.</param>
/// <param name="IsHard">Whether it will be hard, true, or mild; null for a viewer who can't know, whom the Host never tells.</param>
/// <param name="Readers">The Sides that paid to read that. Who has the forecast knows them.</param>
public sealed record ForecastView(DefinitionId Shock, float HitsInSeconds, bool? IsHard, ValueList<SideId> Readers)
{
    /// <summary>True while others don't have the forecast yet.</summary>
    public bool IsEarly { get; init; }
}

/// <summary>A shock that is on, which everybody sees.</summary>
public sealed record ShockView(DefinitionId Shock, bool IsHard, float SecondsLeft);
