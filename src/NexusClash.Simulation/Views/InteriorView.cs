using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>The inside of a building that takes Units in: how many fit, who is there, and whether it takes nobody after an evacuation.</summary>
public sealed record InteriorView(int Places, bool IsClosed, ValueList<InsideUnitView> Units)
{
    /// <summary>The inside of <paramref name="building"/> in <paramref name="match"/>; null when no Unit can go in.</summary>
    internal static InteriorView? Of(Match match, BuildingState building)
    {
        int places = match.Definitions.GetBuilding(building.Definition).Places;
        if (places <= 0)
        {
            return null;
        }

        List<InsideUnitView> inside = [];
        foreach (UnitState unit in match.UnitsInside)
        {
            if (unit.Inside == building.Id)
            {
                inside.Add(new InsideUnitView(
                    unit.Id, unit.Definition, unit.Hp, unit.MaxHp,
                    unit.Retraining?.To, unit.Retraining?.Progress ?? 0f, unit.Retraining?.RemainingSeconds ?? 0f));
            }
        }

        return new InteriorView(places, building.IsClosedToUnits, [.. inside]);
    }
}

/// <summary>
/// A Unit inside a building, which no <see cref="MatchView.Units"/> lists: what it is, its HP, and while it
/// Retrains the <see cref="Job"/> it takes, how far it is (0 to 1) and the seconds left.
/// </summary>
public sealed record InsideUnitView(EntityId Id, DefinitionId Definition, int Hp, int MaxHp, DefinitionId? Job, float Progress, float RemainingSeconds);
