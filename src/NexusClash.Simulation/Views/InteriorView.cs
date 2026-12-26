using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>
/// The inside of a building that takes Units in: how many fit, who is there, whether it takes nobody after an evacuation,
/// and how fast its crew makes it work (<see cref="CrewSpeed"/>, 1 for its own rate; null when it takes no crew).
/// </summary>
public sealed record InteriorView(int Places, bool IsClosed, ValueList<InsideUnitView> Units, float? CrewSpeed = null)
{
    /// <summary>How many people it keeps safe in a Storm besides its crew; 0 for none.</summary>
    public int ShelterPlaces { get; init; }

    /// <summary>The inside of <paramref name="building"/> in <paramref name="match"/>; null when no Unit can go in.</summary>
    internal static InteriorView? Of(Match match, BuildingState building)
    {
        BuildingRecord record = match.Definitions.GetBuilding(building.Definition);
        CrewRecord? crew = match.CrewOf(building);
        int places = record.Crew != null && crew == null ? 0 : match.PlacesOf(building);
        int shelter = match.ShelterPlacesOf(building);
        if (match.BedsIn(building) == 0 && ((places <= 0 && shelter <= 0) || (record.Crew != null && crew == null)))
        {
            return null;
        }

        List<InsideUnitView> inside = [];
        foreach (UnitState unit in match.UnitsInsideOf(building.Id))
        {
            inside.Add(new InsideUnitView(
                unit.Id, unit.Definition, unit.Hp, unit.MaxHp,
                unit.Retraining?.To, unit.Retraining?.Progress ?? 0f, unit.Retraining?.RemainingSeconds ?? 0f,
                TickRate.SecondsOf(unit.TicksToRest), match.IsHungry(unit), unit.Refuge != null, Match.IsPatient(unit) ? match.SecondsInBedOf(unit) : null));
        }

        return new InteriorView(places, building.IsClosedToUnits, [.. inside], crew != null ? match.WorkSpeedOf(building) : null) { ShelterPlaces = shelter };
    }
}

/// <summary>
/// A Unit inside a building, which no <see cref="MatchView.Units"/> lists: what it is, its HP, and while it
/// Retrains the <see cref="Job"/> it takes, how far it is (0 to 1) and the seconds left. After a long shift it owes <see cref="RestSeconds"/> of rest; a hungry one works slower.
/// One that is only <see cref="IsSheltering"/> from a Storm takes none of the places of the crew, and neither does one that lies there hurt, for <see cref="HurtSeconds"/> more.
/// </summary>
public sealed record InsideUnitView(EntityId Id, DefinitionId Definition, int Hp, int MaxHp, DefinitionId? Job, float Progress, float RemainingSeconds, float RestSeconds = 0f, bool IsHungry = false, bool IsSheltering = false, float? HurtSeconds = null);
