using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of the Weather, and of how its own Side is prepared.</summary>
public static partial class Observer
{
    private static WeatherView? WeatherViewOf(Match match, SideId? side)
    {
        if (match.Weather is not WeatherState weather)
        {
            return null;
        }

        WeatherRecord cycle = match.Mode.Weather!;
        WeatherPhase phase = side is SideId viewer ? match.PhaseFor(viewer) : weather.Phase;
        bool isEarly = phase != weather.Phase;
        int ahead = side is SideId own ? match.ForecastSecondsOf(own) : 0;
        bool hasVane = ahead > 0;
        bool knows = side == null || phase != WeatherPhase.Calm || hasVane;
        bool isUnnamed = side is SideId guesser && match.Environment.Storm!.IsSilent && phase != WeatherPhase.Storm && match.StormsKnownTo(guesser) == 0;
        float left = TickRate.SecondsOf(weather.TicksLeft);
        return new WeatherView(
            phase,
            weather.Number,
            isEarly ? match.SecondsToStormOrEnd : phase == WeatherPhase.Calm ? left - ahead : left,
            phase switch
            {
                // One that is held back may have longer to go than a whole Calm.
                WeatherPhase.Calm => SimMath.Max(cycle.CalmSeconds, left) - ahead,
                WeatherPhase.Omen => cycle.OmenSeconds + ahead,
                _ => cycle.StormSeconds,
            })
        {
            Strength = knows ? match.StormStrength : 0,
            WorseHalves = weather.WorseHalves,
            WorsePercent = weather.WorsePercent,
            IsHeldBack = weather.IsHeldBack,
            WindYaw = knows && !isUnnamed ? match.ComingStorm.WindYaw : null,
            IsUnnamed = isUnnamed,
            IsMuddy = match.MudNow != null,
            SightPercent = match.SightPercentNow,
            Coming = side is SideId reader ? StormsAhead(match, weather, match.StormsKnownTo(reader)) : [],
            Strikes = isUnnamed ? [] : StrikesFor(match, weather, side, phase, hasVane),
        };
    }

    private static GroundView? GroundViewOf(Match match) => !match.HasTimedGround ? null
        : new GroundView(match.ClosedGround, [.. match.GroundAhead.Changes.Select(change => new GroundChangeView(TickRate.SecondsOf(change.Ticks), change.Closed, change.IsStorm))])
        {
            Islands = [.. match.Islands.Where(island => island.Start > 0).Select(island => new IslandView(island.Mark, island.Center, island.Percent, (match.LeaningIslands & (1 << (island.Mark - 1))) != 0, island.FallsInStorm > 0))],
            Flows = match.GroundFlows,
            Gates = [.. Enumerable.Range(1, MapTerrain.MostMarks).Where(mark => match.GateOf(mark) != null).Select(mark => new GroundGateView(mark, match.GateOf(mark)!.Value, (match.ShutGates & (1 << (mark - 1))) != 0))],
        };

    private static ValueList<ComingStormView> StormsAhead(Match match, WeatherState weather, int count)
    {
        if (count == 0)
        {
            return [];
        }

        int first = weather.Number + (weather.Phase == WeatherPhase.Storm ? 1 : 0);
        var storms = new ComingStormView[count];
        for (int i = 0; i < count; i++)
        {
            (int strength, float windYaw) = match.StormAhead(first + i);
            storms[i] = new ComingStormView(first + i, strength, windYaw);
        }

        return [.. storms];
    }

    private static ValueList<StrikeMarkView> StrikesFor(Match match, WeatherState weather, SideId? side, WeatherPhase phase, bool hasVane)
    {
        WeatherRecord cycle = match.Mode.Weather!;
        bool isMarked = hasVane && weather.Phase == WeatherPhase.Calm && weather.TicksLeft <= cycle.VaneMarkSeconds * TickRate.TicksPerSecond;
        if (phase != WeatherPhase.Omen && !isMarked)
        {
            return [];
        }

        List<StrikeMarkView> marks = [];
        for (int i = 0; i < cycle.StrikesShown; i++)
        {
            (EntityId target, Vector3 place) = match.StrikeTarget(i);
            BuildingState? building = match.TryGetBuilding(target, out BuildingState hit) ? hit : null;
            bool isKnown = side is not SideId viewer
                || (building != null ? match.AreAllies(viewer, building.Side) || match.Fog.IsVisibleTo(viewer, building.Id) : match.Fog.IsVisible(viewer, place));
            if (isKnown && (weather.Phase != WeatherPhase.Calm || IsNearVane(match, side, place, cycle.VaneMarkRadius)))
            {
                marks.Add(new StrikeMarkView(target, place, building != null && match.Definitions.GetBuilding(building.Definition).Exposure is { IsGrounded: true }));
            }
        }

        return [.. marks];
    }

    private static bool IsNearVane(Match match, SideId? side, Vector3 place, float radius)
    {
        foreach (BuildingState building in match.Buildings)
        {
            if (building.Side == side && match.IsVaneAtWork(building) && Movement.UnitMover.FlatDistance(building.Position, place) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    private static SideShelterView? ShelterViewOf(Match match, SideId side)
    {
        if (match.WeatherOf(side) is not SideWeather own || match.Weather == null || match.AreStormsHarmless)
        {
            return null;
        }

        int places = 0;
        int free = 0;
        List<BuildingState> shelters = [];
        foreach (BuildingState building in match.SheltersFor(side))
        {
            if (building.IsOperational)
            {
                int open = match.FreeShelterIn(building, side);
                places += building.Side == side ? match.ShelterPlacesOf(building) : open;
                free += open;
                shelters.Add(building);
            }
        }

        int outside = 0;
        List<UnitState> withoutPlace = [];
        foreach (UnitState unit in match.Units)
        {
            if (unit.Side == side && unit.IsAlive)
            {
                outside++;
                if (unit.Refuge is not { Building.IsNone: false })
                {
                    withoutPlace.Add(unit);
                }
            }
        }

        return new SideShelterView(places, free, outside, own.IsBellOn) { Farthest = withoutPlace.Count > free ? FarthestFrom(shelters, withoutPlace) : EntityId.None, HasVane = match.ForecastSecondsOf(side) > 0 };
    }

    private static EntityId FarthestFrom(List<BuildingState> shelters, List<UnitState> units)
    {
        EntityId farthest = EntityId.None;
        float longest = -1f;
        foreach (UnitState unit in units)
        {
            float nearest = float.MaxValue;
            foreach (BuildingState shelter in shelters)
            {
                nearest = SimMath.Min(nearest, Match.DistanceToEdge(shelter, unit.Position));
            }

            (farthest, longest) = nearest > longest ? (unit.Id, nearest) : (farthest, longest);
        }

        return farthest;
    }
}
