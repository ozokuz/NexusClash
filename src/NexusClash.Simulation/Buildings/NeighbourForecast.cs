using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What placing a building would do for it and for the buildings of its Side it would touch, worked out from a
/// <see cref="MatchView"/> alone so that a LAN Guest's preview knows it too. The Side's Construction sites count
/// as if they were finished, since they will be; a building under Deconstruction doesn't count.
/// </summary>
/// <param name="Bonus">What the new building gets once finished.</param>
/// <param name="Neighbours">The buildings it would touch, in the view's order.</param>
public sealed record NeighbourForecast(NeighbourBonus Bonus, ValueList<NeighbourGain> Neighbours)
{
    /// <summary>
    /// The forecast for <paramref name="side"/>'s <paramref name="definition"/>, turned by <paramref name="rotation"/>, with its
    /// footprint centred on <paramref name="position"/>; null when the Side's Faction has no such rule.
    /// </summary>
    public static NeighbourForecast? Of(
        MatchView view, MatchDefinitions definitions, SideId side, DefinitionId definition, Vector3 position, BuildRotation rotation)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        if (view.SideOf(side) is not SideView own || definitions.GetFaction(own.Faction).Neighbours is not NeighboursRecord rule
            || !definitions.HasBuilding(definition))
        {
            return null;
        }

        BuildingRecord record = definitions.GetBuilding(definition);
        Vector2 footprint = BuildGrid.FootprintOf(record, rotation);
        List<NeighbourGain> neighbours = [];
        int fitting = 0;
        foreach (BuildingView building in view.Buildings)
        {
            if (!Counts(building, side) || !BuildGridTouch.Touches(position, footprint, building.Position, building.Footprint))
            {
                continue;
            }

            bool fits = rule.Fit(definition, building.Definition);
            fitting += fits ? 1 : 0;
            (int count, int fittingIt) = NeighboursOf(view, rule, building);
            BuildingRecord touched = definitions.GetBuilding(building.Definition);
            int extra = building.Detail?.Neighbours?.Extra ?? 0;
            neighbours.Add(new NeighbourGain(
                building.Id, fits, NeighbourBonus.Of(rule, touched, count, fittingIt, extra),
                NeighbourBonus.Of(rule, touched, count + 1, fittingIt + (fits ? 1 : 0), extra)));
        }

        return new NeighbourForecast(NeighbourBonus.Of(rule, record, neighbours.Count, fitting), [.. neighbours]);
    }

    private static (int Count, int Fitting) NeighboursOf(MatchView view, NeighboursRecord rule, BuildingView building)
    {
        int count = 0;
        int fitting = 0;
        foreach (BuildingView other in view.Buildings)
        {
            if (other.Id != building.Id && Counts(other, building.Side)
                && BuildGridTouch.Touches(building.Position, building.Footprint, other.Position, other.Footprint))
            {
                count++;
                fitting += rule.Fit(building.Definition, other.Definition) ? 1 : 0;
            }
        }

        return (count, fitting);
    }

    private static bool Counts(BuildingView building, SideId side) => building.Side == side && building.IsDeconstructing != true;
}

/// <summary>A building the new one would touch: whether the two fit, and its bonus <paramref name="Before"/> and <paramref name="After"/>.</summary>
public readonly record struct NeighbourGain(EntityId Building, bool Fits, NeighbourBonus Before, NeighbourBonus After);
