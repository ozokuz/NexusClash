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
        if (match.BedsIn(building) == 0 && !building.KnowHow.HasCellar && ((places <= 0 && shelter <= 0) || (record.Crew != null && crew == null)))
        {
            return null;
        }

        List<InsideUnitView> inside = [];
        foreach (UnitState unit in match.UnitsInsideOf(building.Id))
        {
            inside.Add(InsideUnitView.Of(match, unit) with { IsGuest = unit.Side != building.Side });
        }

        return new InteriorView(places, building.IsClosedToUnits, [.. inside], crew != null ? match.WorkSpeedOf(building) : null) { ShelterPlaces = shelter };
    }
}

/// <summary>
/// A Unit inside a building, which no <see cref="MatchView.Units"/> lists: what it is, its HP, and while it
/// Retrains the <see cref="Job"/> it takes, how far it is (0 to 1) and the seconds left. After a long shift it owes <see cref="RestSeconds"/> of rest; a hungry one works slower.
/// One that is only <see cref="IsSheltering"/> from a Storm takes none of the places of the crew, and neither does one that lies there hurt, for <see cref="HurtSeconds"/> more.
/// </summary>
public sealed record InsideUnitView(EntityId Id, DefinitionId Definition, int Hp, int MaxHp, DefinitionId? Job, float Progress, float RemainingSeconds, float RestSeconds = 0f, bool IsHungry = false, bool IsSheltering = false, float? HurtSeconds = null)
{
    /// <summary>The Good that one who was carried in wounded lies there for, however long that takes; null for anybody else.</summary>
    public DefinitionId? WaitsFor { get; init; }

    /// <summary>True for one of another Side, who has a place there and goes when its own Side calls.</summary>
    public bool IsGuest { get; init; }

    internal static InsideUnitView Of(Match match, UnitState unit) => new(
        unit.Id, unit.Definition, unit.Hp, unit.MaxHp,
        unit.Retraining?.To, unit.Retraining?.Progress ?? 0f, unit.Retraining?.RemainingSeconds ?? 0f,
        TickRate.SecondsOf(unit.TicksToRest), match.IsHungry(unit), unit.Refuge != null, unit.IsPatient ? match.SecondsInBedOf(unit) : null)
    {
        WaitsFor = match.RemedyAwaitedBy(unit),
    };
}
