using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer may know of the buildings to learn in, of strange places and of who carries a laboratory.</summary>
public static partial class Observer
{
    private static LearningView? LearningOf(Match match, BuildingState building) =>
        building.IsUnderConstruction || !match.IsLearningBuilding(building) ? null : new LearningView(building.Learning.IsDomeOpen, building.Learning.TestSeconds > 0f);

    private static LearningDetail? LearningDetailOf(Match match, BuildingState building)
    {
        if (building.IsUnderConstruction || !match.IsLearningBuilding(building) || match.ResearchOf(building.Side) is not SideResearch research)
        {
            return null;
        }

        BuildingRecord record = match.Definitions.GetBuilding(building.Definition);
        LearningState state = building.Learning;
        PaperCopy? copy = research.CopyAt(building.Id);
        return new LearningDetail
        {
            Copying = copy?.Technology,
            CopyPercent = PercentOf(copy?.Seconds ?? 0f, match.Mode.Research!.CopySeconds),
            Desks = match.DesksIn(building),
            HasComforts = match.HasComforts(building),
            Test = state.Test,
            TestPercent = state.TestSeconds > 0f && match.TestAt(building) is TestRecord test ? 100 - PercentOf(state.TestSeconds, test.Seconds) : 0,
            WatchedPercent = record.Sky != null && match.Weather is { Phase: WeatherPhase.Omen or WeatherPhase.Storm } weather ? PercentOf(state.Watched, TickRate.SecondsOf(match.TicksOf(weather.Phase))) : 0,
            Place = state.Place,
            PlacePercent = state.IsPacking ? 0 : PercentOf(state.Surveyed, record.Expedition?.Seconds ?? 0),
            PackedPercent = state.IsPacking ? PercentOf(state.Surveyed, record.Expedition!.PackSeconds) : null,
            PackedFor = state.IsPacking ? state.PackedFor : null,
        };
    }

    private static int PercentOf(float done, float whole) => whole <= 0f ? 0 : SimMath.Clamp((int)(100f * done / whole), 0, 100);

    private static ValueList<StrangePlaceView> StrangePlacesFor(Match match, SideId? viewer)
    {
        if (match.StrangePlaces.Count == 0)
        {
            return [];
        }

        List<StrangePlaceView> places = [];
        foreach (StrangePlace place in match.StrangePlaces)
        {
            if (viewer is not SideId side)
            {
                places.Add(new StrangePlaceView(place.Number, place.Kind, place.Position, place.IsTaken));
            }
            else if (place.IsKnownTo(side))
            {
                places.Add(new StrangePlaceView(place.Number, place.Kind, place.Position, place.IsKnownTakenTo(side)));
            }
        }

        return [.. places];
    }

    private static ValueList<CarriedBuildingView> CarriedBuildingsFor(Match match, SideId? viewer)
    {
        if (match.LaboratoriesOnTheWay.Count == 0)
        {
            return [];
        }

        List<CarriedBuildingView> all = [];
        foreach (LaboratoryOnTheWay carried in match.LaboratoriesOnTheWay)
        {
            if (!carried.IsDown && (TryLocate(match, carried.First, viewer, out _) || TryLocate(match, carried.Second, viewer, out _)))
            {
                all.Add(new CarriedBuildingView(carried.First, carried.Second, carried.Laboratory, IsTeam(match, viewer, carried.Side) ? carried.To : null));
            }
        }

        return [.. all];
    }

    private static UnitActivity? LaboratoryActivityOf(Match match, UnitState unit) =>
        match.LaboratoryOf(unit.Id) is LaboratoryOnTheWay carried ? new UnitActivity(UnitActivityKind.CarryingLaboratory, carried.Laboratory) : null;
}
