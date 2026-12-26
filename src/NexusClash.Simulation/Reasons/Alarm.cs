using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Reasons;

/// <summary>One cause that keeps buildings of the viewer waiting until somebody does something about it: ten signs are nearly always one cause.</summary>
/// <param name="Cause">The last step of their chains.</param>
/// <param name="Stopped">The buildings it stops, in entity-id order.</param>
/// <param name="Chain">The chain of the first of them.</param>
public sealed record Alarm(ReasonStep Cause, ValueList<EntityId> Stopped, Standstill Chain)
{
    /// <summary>The most a player is told of at once.</summary>
    public const int Most = 5;

    /// <summary>What stops the buildings <paramref name="view"/>'s viewer gives Orders for: the cause that stops the most first, then the one that stops the oldest building. Nothing for a Spectator.</summary>
    public static IReadOnlyList<Alarm> Of(MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        List<(EntityId Building, Standstill Chain)> stuck = [];
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Detail?.Standstill is { Weight: StandstillWeight.Stuck } chain && view.Controlled.Contains(building.Side))
            {
                stuck.Add((building.Id, chain));
            }
        }

        return [.. stuck
            .GroupBy(each => Named(each.Chain.Cause))
            .Select(group => new Alarm(group.First().Chain.Cause, [.. group.Select(each => each.Building)], group.First().Chain))
            .OrderByDescending(alarm => alarm.Stopped.Count)
            .ThenBy(alarm => alarm.Stopped[0])
            .Take(Most)];
    }

    /// <summary>What makes two causes one: what it is, where, and of which Good. How much differs from building to building.</summary>
    private static (ReasonKind, EntityId, EntityId, DefinitionId?, System.Numerics.Vector3?) Named(ReasonStep cause) => (cause.Kind, cause.At, cause.Other, cause.Good, cause.Place);
}
