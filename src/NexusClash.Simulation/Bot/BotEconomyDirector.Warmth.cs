using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Keeps what the Bot builds warm in a world where cold buildings freeze shut (<see cref="WarmthRecord"/>): it gathers what its fires burn, puts one more fire beside what stands in the cold, and lets
/// them burn low in a Storm it hasn't the fuel for. A Side that minds no cold does none of this.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Places the Station for fuel, a fire or the Station for what a fire costs, whichever is due first; true when it placed one.</summary>
    private bool TryKeepWarm(BotWorld w)
    {
        if (!w.Match.FeelsCold(w.Side) || FireOf(w) is not { Hearth: HearthRecord hearth } fire || CountStandingStations(w) < w.Tuning.StationsBeforeFuel)
        {
            return false;
        }

        if (!w.HasActiveOrBuildingStationServingDeposits(hearth.Good))
        {
            return TryPlaceStationFor(w, hearth.Good);
        }

        List<BuildingState> cold = [.. w.Buildings.Where(building => building.IsAlive && !building.IsDeconstructing && WouldFreeze(w, building) && !_placement.IsWarmAt(w, building.Position))];
        if (cold.Count == 0 || w.Stockpile[hearth.Good] < w.Tuning.FuelPerFire * (1 + Fires(w).Count()) || w.Buildings.Any(building => building.IsAlive && building.IsUnderConstruction && building.Definition == fire.Id))
        {
            return false;
        }

        // The last of what a fire costs is for the fire beside the Station that gathers more of it: once that is frozen shut there would never be another.
        foreach (GoodAmount cost in fire.Cost)
        {
            if (w.Stockpile[cost.Good] < 2 * cost.Amount && !w.HasActiveOrBuildingStationServingDeposits(cost.Good))
            {
                return TryPlaceStationFor(w, cost.Good);
            }
        }

        cold = [.. cold.OrderByDescending(building => w.StationGoodOf(building) is DefinitionId good && fire.Cost[good] > 0)];
        return w.MayPlace(fire.Id) && w.CanAfford(fire.Cost) && _placement.TryPlaceFire(w, fire, cold);
    }

    /// <summary>Has every fire burn double in a Storm that what there is to burn lasts for, and low in any other.</summary>
    public static void TickFires(BotWorld w)
    {
        if (!w.Match.FeelsCold(w.Side) || w.Match.SecondsToStorm is not float left || left > w.Tuning.StormBellSeconds)
        {
            return;
        }

        int fires = Fires(w).Count();
        foreach (BuildingState fire in Fires(w))
        {
            HearthRecord hearth = w.Match.Definitions.GetBuilding(fire.Definition).Hearth!;
            bool isShort = w.Stockpile[hearth.Good] < w.Tuning.FuelPerFire * fires;
            if (fire.Warmth.StaysLow != isShort)
            {
                w.Submit(MatchOrder.SetHearth(w.Side, fire.Id, burnsDouble: !isShort));
            }
        }
    }

    /// <summary>One Worker for each fire beyond the reach of haulers that lacks fuel: an idle one, a hauler that waits, or else one who gathers the fuel.</summary>
    private void SendWorkersToFires(BotWorld w)
    {
        if (!w.Match.FeelsCold(w.Side) || w.Match.Stores is not LocalStores stores)
        {
            return;
        }

        foreach (BuildingState fire in Fires(w))
        {
            DefinitionId fuel = w.Match.Definitions.GetBuilding(fire.Definition).Hearth!.Good;
            if (stores.CircleOf(fire.Id) != null || stores.RoomAt(fire.Id, fuel) <= 0 || w.Stockpile[fuel] <= 0 || w.Units.Any(unit => stores.AskOf(unit.Id)?.To == fire.Id))
            {
                continue;
            }

            UnitState? carrier = _idleWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false })
                ?? _haulersBuffer.Find(hauler => hauler.Gathering is { HasCargo: false } && stores.HaulOf(hauler.Id) == null)
                ?? _gatheringWorkersBuffer.Find(worker => worker.Gathering is { HasCargo: false } job && w.Building(job.Station) is BuildingState at && w.StationGoodOf(at) == fuel);
            if (carrier != null && w.Submit(MatchOrder.Carry(w.Side, [carrier.Id], fire.Id, good: fuel)).Applied)
            {
                _idleWorkersBuffer.Remove(carrier);
                _gatheringWorkersBuffer.Remove(carrier);
                _haulersBuffer.Remove(carrier);
            }
        }
    }

    /// <summary>True for a Worker on its way to a fire with fuel.</summary>
    private static bool IsFeedingFire(BotWorld w, UnitState unit) =>
        w.Match.Stores?.AskOf(unit.Id) is CarryAsk ask && w.Building(ask.To) is { IsOperational: true } fire && w.Match.Definitions.GetBuilding(fire.Definition).Hearth != null;

    /// <summary>Takes those who gather more fuel than the fires need from it, so that they gather something else; one stays.</summary>
    private void FreeWorkersFromFuel(BotWorld w)
    {
        for (int i = _gatheringWorkersBuffer.Count - 1; i >= 0; i--)
        {
            UnitState worker = _gatheringWorkersBuffer[i];
            if (worker.Gathering is { HasCargo: false } job && w.Building(job.Station) is BuildingState at && w.Roster.StationIndexOf(w.StationGoodOf(at)) is >= 0 and int station
                && _staff[station] > 1 && HasFuelEnough(w, station) && PickStationNeedingWorker(w, w.Match.Definitions.GetUnit(worker.Definition), w.Stockpile) != null)
            {
                _gatheringWorkersBuffer.RemoveAt(i);
                _idleWorkersBuffer.Add(worker);
                _staff[station]--;
            }
        }
    }

    /// <summary>True for the Station of what fires burn while twice as much lies in store as they and one more want.</summary>
    private bool HasFuelEnough(BotWorld w, int station) => w.Match.FeelsCold(w.Side) && FireOf(w)?.Hearth is HearthRecord hearth && w.Roster.StationGoods[station] == hearth.Good
        && w.Stockpile[hearth.Good] >= 2 * w.Tuning.FuelPerFire * (1 + Fires(w).Count());

    private bool TryPlaceStationFor(BotWorld w, DefinitionId good)
    {
        foreach (DefinitionId id in w.Match.FactionOf(w.Side).Buildings)
        {
            if (w.Match.Definitions.GetBuilding(id).StationGood == good && w.MayPlace(id))
            {
                return _placement.TryPlaceResourceStation(w, id, good);
            }
        }

        return false;
    }

    /// <summary>The building with a fire that its Faction builds; null without one.</summary>
    private static BuildingRecord? FireOf(BotWorld w) =>
        w.Match.FactionOf(w.Side).Buildings.Select(w.Match.Definitions.GetBuilding).FirstOrDefault(building => building is { Buildable: true, Hearth: not null });

    private static IEnumerable<BuildingState> Fires(BotWorld w) => w.Buildings.Where(building => building.IsOperational && w.Match.Definitions.GetBuilding(building.Definition).Hearth != null);

    private static int CountStandingStations(BotWorld w) => w.Buildings.Count(building => building.IsOperational && w.StationGoodOf(building) != null);

    private static bool WouldFreeze(BotWorld w, BuildingState building) => w.Match.WouldFreeze(w.Side, building.Definition);
}
