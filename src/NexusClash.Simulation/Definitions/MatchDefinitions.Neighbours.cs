using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about neighbours, Stations that gather around any Deposit, fields, paid arrivals, weapons that kill their user and home ground.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateNeighbours(FactionRecord faction)
    {
        if (faction.Neighbours is not NeighboursRecord rule)
        {
            return;
        }

        string owner = $"the neighbours of Faction \"{faction.Id}\"";
        if (!(rule.Share >= 0f) || !(rule.FittingShare >= rule.Share) || rule.MostCounted <= 0)
        {
            throw new ArgumentException($"{owner} count for nothing, or for less when they fit.");
        }

        if (rule.LeastDamageTaken is not (> 0f and <= 1f))
        {
            throw new ArgumentException($"{owner} may keep all damage off a building, or add to it.");
        }

        HashSet<(DefinitionId One, DefinitionId Other)> known = [];
        foreach (FittingPair pair in rule.Fitting)
        {
            RequireBuilding(pair.One, owner);
            RequireBuilding(pair.Other, owner);
            if (known.Contains((pair.Other, pair.One)) || !known.Add((pair.One, pair.Other)))
            {
                throw new ArgumentException($"{owner} list \"{pair.One}\" and \"{pair.Other}\" twice.");
            }
        }
    }

    private static void ValidateField(BuildingRecord building)
    {
        if (building.Field is { } field
            && !(building.IsAutomaticFactory && field is { CyclesUntilTired: > 0, RestSeconds: > 0f, TiredOutput: > 0f and <= 1f }))
        {
            throw new ArgumentException($"building \"{building.Id}\" has a field but no cycle, or one that can't tire and rest.");
        }
    }

    private static void ValidateGathersAroundDeposits(BuildingRecord building)
    {
        if (building.GathersAroundDeposits && building.StationGood == null)
        {
            throw new ArgumentException($"building \"{building.Id}\" gathers around Deposits but names no Good.");
        }

        if (building.StationLoad < 0 || (building.StationLoad > 0 && building.StationGood == null))
        {
            throw new ArgumentException($"building \"{building.Id}\" limits the loads brought to it but is no Station, or limits them below nothing.");
        }
    }

    private void ValidateArrivalPrice(BuildingRecord building)
    {
        if (building.Arrivals?.Price is not ArrivalPriceRecord price)
        {
            return;
        }

        string owner = $"the arrivals of building \"{building.Id}\"";
        RequireGood(price.Cost.Good, owner);
        if (price.Cost.Amount <= 0 || price.TimeCut is not (> 0f and <= 1f))
        {
            throw new ArgumentException($"{owner} take no Goods, or save no time or more than there is.");
        }
    }

    private static void ValidateKillsUser(UnitRecord unit)
    {
        if (unit.Weapon is { KillsUser: true } weapon && (weapon.Magazine != null || weapon.FiresFreely || unit.Hero != null))
        {
            throw new ArgumentException($"Unit \"{unit.Id}\" dies by its own strike, which only an ordinary Unit's melee weapon can do.");
        }
    }

    private static void ValidateHomeGround(UnitRecord unit)
    {
        if (unit.HomeGround is HomeGroundRecord home && !(home is { Radius: > 0f, DamageFactor: >= 1f, DamageTakenFactor: > 0f and <= 1f }))
        {
            throw new ArgumentException($"Unit \"{unit.Id}\" has a home ground without a size, or one that weakens it.");
        }
    }
}
