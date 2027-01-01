using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Places;

/// <summary>Where a viewer knows of special places, told by their pieces: one mark for each place, in the middle of what still stands of it. A used up place has none.</summary>
public static class PlaceMarks
{
    /// <summary>Two pieces of the same kind no further apart than this are of one place, in metres. Two places are always further apart.</summary>
    private const float SamePlaceWithin = 20f;

    public static IReadOnlyList<(SpecialPlaceDefinition Place, Vector3 Middle)> Of(MatchView view, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(config);
        List<(SpecialPlaceDefinition Place, Vector3 Sum, int Pieces)> found = [];
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit.IsDepleted || deposit.Fill is not DefinitionId fill || config.FindPlaceOf(fill) is not SpecialPlaceDefinition place)
            {
                continue;
            }

            int known = found.FindIndex(other => other.Place == place && Vector3.Distance(other.Sum / other.Pieces, deposit.Position) < SamePlaceWithin);
            if (known < 0)
            {
                found.Add((place, deposit.Position, 1));
            }
            else
            {
                found[known] = (place, found[known].Sum + deposit.Position, found[known].Pieces + 1);
            }
        }

        return found.ConvertAll(place => (place.Place, place.Sum / place.Pieces));
    }
}
