using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Environments a match can be played in.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, EnvironmentRecord> _environmentsById;

    /// <summary>
    /// The Environments a match may name; never empty. The first is the default. They may list Raw resources
    /// that are no Goods here, as a match keeps only the Goods of its own Environment (<see cref="ReachableBy"/>).
    /// </summary>
    public ValueList<EnvironmentRecord> Environments { get; }

    /// <summary>The Environment <paramref name="id"/>, or the default one when none is named. Throws when there is no such Environment.</summary>
    public EnvironmentRecord EnvironmentOrDefault(DefinitionId? id)
    {
        if (id is not { } named)
        {
            return Environments[0];
        }

        return _environmentsById.TryGetValue(named, out EnvironmentRecord? environment)
            ? environment
            : throw new ArgumentException($"The match has no Environment \"{named}\".", nameof(id));
    }

    /// <summary>
    /// These definitions with the costs of buildings, Units, Retraining and a Hero's return as <paramref name="played"/> has them: where no
    /// Wood grows, a House stands on Petrified Wood.
    /// </summary>
    public MatchDefinitions WithCostsIn(EnvironmentRecord played)
    {
        ArgumentNullException.ThrowIfNull(played);
        ValueList<CostSwap> swaps = played.CostSwaps;
        return swaps.Count == 0 ? this : new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit with { BuildCost = CostSwap.In(unit.BuildCost, swaps) })],
            [.. Buildings.Select(building => building with
            {
                Cost = CostSwap.In(building.Cost, swaps),
                HeroHome = building.HeroHome is HeroHomeRecord home ? home with { ReviveCost = CostSwap.In(home.ReviveCost, swaps) } : null,
                Retrains = [.. building.Retrains.Select(change => change with { Cost = CostSwap.In(change.Cost, swaps) })],
            })],
            Recipes,
            Factions,
            Modes,
            Environments);
    }

    private void ValidateEnvironments()
    {
        if (Environments.Count == 0)
        {
            throw new ArgumentException("The match has no Environment to play in.");
        }

        foreach (EnvironmentRecord environment in Environments)
        {
            if (environment.MaxElevationLevels is < 0 or > MapSettings.MaxElevationLevels)
            {
                throw new ArgumentException($"Environment \"{environment.Id}\" allows {environment.MaxElevationLevels} Elevation levels; a Map has 0 to {MapSettings.MaxElevationLevels}.");
            }

            ValidateShocks(environment);
            HashSet<DefinitionId> modes = [];
            foreach (EnvironmentModeRecord own in environment.Modes)
            {
                if (!_modesById.ContainsKey(own.Mode) || !modes.Add(own.Mode))
                {
                    throw new ArgumentException($"Environment \"{environment.Id}\" has Raw resources for a Match mode \"{own.Mode}\", which doesn't exist or already has some.");
                }
            }
        }
    }
}
