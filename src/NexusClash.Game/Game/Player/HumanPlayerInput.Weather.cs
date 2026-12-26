using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>Shelter from the local player: from the Omen until the Storm is over, a right-click on an own building with places for people sends the selected Units in.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>"Right-click to shelter in the HQ (3/12)"; empty where the click means something else.</summary>
    public string ShelterHintFor(Building? building) => ShelterIn(building) is InteriorView interior
        ? $"Right-click to shelter in the {building!.DisplayName} ({interior.Units.Count(unit => unit.IsSheltering)}/{interior.ShelterPlaces})"
        : string.Empty;

    /// <summary>The places of <paramref name="building"/> that the selected Units can go for now; null for none.</summary>
    private InteriorView? ShelterIn(Building? building) =>
        building is { IsAlive: true, Shown: { IsUnderConstruction: not true, Detail.Interior: { ShelterPlaces: > 0 } interior } } && building.Side == LocalSide
        && _selection.SelectedUnits.Count > 0 && ActiveMatch is { HasMatchEnded: false, LastView.Weather.Phase: WeatherPhase.Omen or WeatherPhase.Storm } ? interior : null;

    private bool TryRightClickShelter(Building building)
    {
        if (ShelterIn(building) == null)
        {
            return false;
        }

        List<Unit> units = [.. _selection.SelectedUnits];
        SetRetrainJob(null);
        PingOrder(MatchOrderKind.TakeShelter, building, building.GlobalPosition);
        UnitCommandService.TakeShelter(units, building, ActiveMatch);
        return true;
    }
}
