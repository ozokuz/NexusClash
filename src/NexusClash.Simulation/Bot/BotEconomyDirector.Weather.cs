using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Brings the people of the Bot through a Storm, simply: it rings the bell late in the Omen, and builds a Shelter when not everyone has a place.
/// The match lets them out and back to work once the Storm has passed.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How long before the Storm the Bot rings: enough to walk home, without losing more work than that.</summary>
    private const float BellSeconds = 60f;

    /// <summary>How long before the Storm a Shelter comes before all other building.</summary>
    private const float ShelterFirstSeconds = 240f;

    /// <summary>Rings the bell when the Storm is close.</summary>
    public static void TickBell(BotWorld w)
    {
        if (w.Match.SecondsToStorm is float left && left <= BellSeconds && w.Match.PhaseFor(w.Side) != WeatherPhase.Calm && !w.Match.IsBellOn(w.Side))
        {
            w.Submit(MatchOrder.Bell(w.Side, rings: true));
        }
    }

    /// <summary>Has its power off for as long as a Storm would burn something out. An HQ alone never does, and goes on charging Robots.</summary>
    public static void TickMainSwitch(BotWorld w)
    {
        bool isOff = w.Match.IsSwitchedOff(w.Side);
        if (w.Match.IsOverloading ? !isOff && w.Match.CanBurnOut(w.Side) : isOff)
        {
            w.Submit(MatchOrder.SwitchPower(w.Side, on: isOff));
        }
    }

    /// <summary>The Shelter to build next: the first in the mode's list, while the finished and planned places are fewer than the people who aren't in a crew; null when there is room for all, or no Storm ever comes.</summary>
    private static BuildingRecord? ShelterDue(BotWorld w)
    {
        if (w.Match.SecondsToStorm == null)
        {
            return null;
        }

        if (SparePlaces(w, isPlanned: true) >= 0)
        {
            return null;
        }

        foreach (DefinitionId id in w.Match.FactionOf(w.Side).Buildings)
        {
            BuildingRecord record = w.Match.Definitions.GetBuilding(id);
            if (record is { Buildable: true, Shelter: not null, Housing: 0 } && w.MayPlace(id))
            {
                return record;
            }
        }

        return null;
    }

    /// <summary>How many more places the Bot has inside than people who aren't in a crew and guests, with those of Shelters it still builds when <paramref name="isPlanned"/>.</summary>
    private static int SparePlaces(BotWorld w, bool isPlanned)
    {
        int places = 0;
        foreach (BuildingState building in w.Buildings)
        {
            places += building.IsAlive && !building.IsDeconstructing && (isPlanned || !building.IsUnderConstruction) ? w.Match.ShelterPlacesOf(building) : 0;
        }

        foreach (UnitState unit in w.Units)
        {
            places -= unit.IsAlive ? 1 : 0;
        }

        foreach (Offers.LodgingState lodging in w.Match.Dealings?.Lodgings ?? [])
        {
            places -= !lodging.IsOver && lodging.Host == w.Side ? lodging.Places : 0;
        }

        // Those who are sheltered already stand on neither list and hold a place each.
        return places - w.Match.CountSheltered(w.Side);
    }

    private static bool IsStormClose(BotWorld w) => w.Match.SecondsToStorm <= ShelterFirstSeconds;
}
