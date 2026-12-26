using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Buildings that make air out of a Good (<see cref="AirSupplyRecord"/>): what they use, and the first one of each Side.</summary>
public sealed partial class Match
{
    /// <summary>How far from the Deposits it is for the first Air Post stands at least and at most, in metres.</summary>
    private const int NearestOpeningPost = 3;
    private const int FurthestOpeningPost = 9;

    private bool HasAirToGive(BuildingState building) => building.AirTicks > 0
        || (Definitions.GetBuilding(building.Definition).AirSupply is AirSupplyRecord supply && _stores?.At(building.Id)?.InTray is GoodsStore tray && tray.Usable(_stores.IndexOf(supply.Good)) > 0);

    /// <summary>For how many more seconds of breathing <paramref name="building"/> has something to make air of.</summary>
    internal float SecondsOfAirAt(BuildingState building) => TickRate.SecondsOf(building.AirTicks)
        + (Definitions.GetBuilding(building.Definition).AirSupply is AirSupplyRecord supply && _stores?.At(building.Id)?.InTray is GoodsStore tray ? tray.Usable(_stores.IndexOf(supply.Good)) * supply.Seconds : 0);

    /// <summary>Once a second, uses up what makes air where somebody breathes it. A building nobody is near uses nothing.</summary>
    private void TickAirSupplies()
    {
        if (Environment.Air == null || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).AirSupply is not AirSupplyRecord supply || building.Side == SideId.Neutral
                || AirReachOf(building, building.Side) is not (> 0f and float reach) || !IsBreathedAt(building, reach))
            {
                continue;
            }

            if (building.AirTicks <= 0 && _stores?.TryUse(building.Id, supply.Good, GoodsFlow.UsedOnUnits) == true)
            {
                building.AirTicks = TicksIn(supply.Seconds);
            }

            building.AirTicks = SimMath.Max(0, building.AirTicks - TickRate.TicksPerSecond);
        }
    }

    private bool IsBreathedAt(BuildingState building, float reach)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.Air != null && unit.IsAlive && DistanceToEdge(building, unit.Position) <= reach && TeamOf(unit.Side) == TeamOf(building.Side))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for a finished building that makes air and has nothing left to make it of.</summary>
    internal bool IsOutOfAir(BuildingState building) => building.IsStanding && Definitions.GetBuilding(building.Definition).AirSupply != null && !HasAirToGive(building);

    /// <summary>Gives each Side whose people carry air its first Air Post, full, by the nearest Deposit that the air of its HQ doesn't reach.</summary>
    private void BuildOpeningPosts()
    {
        if (Environment.Air?.OpeningPost is not DefinitionId id || !Definitions.HasBuilding(id) || Definitions.GetBuilding(id) is not { AirSupply: AirSupplyRecord supply } post)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            if (FactionOf(side).NeedFor(NeedKind.Air) == null || !_buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? hq) || PlaceOfOpeningPost(side, post, hq) is not BuildPlacement place)
            {
                continue;
            }

            EntityId built = AddBuilding(side, id, place);
            StageGoods(built, StoreRole.InTray, [new GoodAmount(supply.Good, supply.Batch * Mode.Stores!.BatchesOf(_stores!.At(built)!.Size))]);
        }
    }

    private BuildPlacement? PlaceOfOpeningPost(SideId side, BuildingRecord post, BuildingState hq)
    {
        float reach = AirReachOf(hq, side);
        List<DepositState> outside = _deposits.FindAll(deposit => DistanceToEdge(hq, deposit.Position) > reach);
        outside.Sort((a, b) => DistanceToEdge(hq, a.Position) is float one && DistanceToEdge(hq, b.Position) is float other && one != other ? one.CompareTo(other) : a.Id.CompareTo(b.Id));
        foreach (DepositState deposit in outside)
        {
            Vector3 home = hq.Position - deposit.Position;
            double towards = SimMath.Atan2(home.Z, home.X);
            for (int ring = NearestOpeningPost; ring <= FurthestOpeningPost; ring++)
            {
                for (int step = 0; step < 16; step++)
                {
                    // Towards the HQ first, then to both sides of that.
                    double angle = towards + ((step % 2 == 0 ? 1 : -1) * ((step + 1) / 2) * SimMath.Pi / 8.0);
                    BuildPlacement place = BuildGrid.Near(post, deposit.Position + new Vector3((float)SimMath.Cos(angle) * ring, 0f, (float)SimMath.Sin(angle) * ring), BuildRotation.Deg0);
                    PlacementCheck check = CheckPlacement(side, post.Id, place, PlacementPurpose.Site);
                    if (check.Rejection is PlacementRejection.None or PlacementRejection.InsufficientResources or PlacementRejection.InFogOfWar
                        && CheckPhysicalRoom(post, place, check.Position) == PlacementRejection.None)
                    {
                        return place;
                    }
                }
            }
        }

        return null;
    }
}
