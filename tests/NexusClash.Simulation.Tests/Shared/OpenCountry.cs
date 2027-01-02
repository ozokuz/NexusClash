using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The shipped worlds without what fills them, for tests of something else that need open ground: the Forest World is a meadow with Clusters of Wood.
/// Take both, the rules for the Map and the definitions for the match. A <see cref="Scenarios.ScenarioBuilder"/> has <see cref="Scenarios.ScenarioBuilder.InOpenCountry"/>.
/// </summary>
internal static class OpenCountry
{
    /// <summary>The whole catalogue, with worlds that have no fill in any Match mode.</summary>
    public static MatchDefinitions Definitions { get; } = Clear(ShippedDefinitions.Create());

    /// <summary>The rules for a 1v1 Map of the first world in Short Combat.</summary>
    public static MapGenerationRules MapRules { get; } = Definitions.Environments[0].ApplyTo(TestMapRules.Shipped());

    /// <summary><paramref name="definitions"/> with the fills taken out of their worlds.</summary>
    public static MatchDefinitions Clear(MatchDefinitions definitions) => definitions.With(environments:
        [.. definitions.Environments.Select(world => world with { Fills = [], Places = [], ComingDeposits = null, MovingFill = null, Modes = [.. world.Modes.Select(mode => mode with { Fills = [], Places = [], ComingDeposits = null, MovingFill = null })] })]);

    /// <summary><paramref name="definitions"/> with <paramref name="fill"/> as all that fills their worlds, in every Match mode. What needs another fill, such as special places and Deposits that come, goes with those: a world that lacks a fill it names is refused.</summary>
    public static MatchDefinitions FilledWith(MatchDefinitions definitions, FillRecord fill)
    {
        MatchDefinitions open = Clear(definitions);
        return open.With(environments: [.. open.Environments.Select(world => world with { Fills = [fill], Modes = [.. world.Modes.Select(mode => mode with { Fills = [fill] })] })]);
    }
}
