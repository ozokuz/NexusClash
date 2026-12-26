using System;
using System.Collections.Generic;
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
            ValidateStorm(environment);
            ValidateCovers(environment);
            ValidateAir(environment);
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
