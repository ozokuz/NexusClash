using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about Piles, Cranking, blasts and half places of the Unit cap.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateWreckage(FactionRecord faction)
    {
        if (faction.Wreckage is not WreckageRecord rule)
        {
            return;
        }

        string owner = $"the wreckage of Faction \"{faction.Id}\"";
        RequireGood(rule.Good, owner);
        if (!(rule.Seconds > 0f) || !(rule.Range >= 0f) || !(rule.BuildingShare >= 0f) || !(rule.UnitShare >= 0f) || rule.UnitMinimum < 0)
        {
            throw new ArgumentException($"{owner} lies there for no time, or has a negative range or amount.");
        }
    }

    private void ValidateCrankAndDelivery(BuildingRecord building)
    {
        string owner = $"building \"{building.Id}\"";
        if (building.DeliveryGood is DefinitionId delivered)
        {
            RequireGood(delivered, owner);
        }

        if (building.Crank is CrankRecord crank
            && (!(crank.WorkFactor > 0f) || !(crank.HpShareLostPerSecond > 0f) || crank.BlastDamage < 0 || !(crank.BlastRadius >= 0f)))
        {
            throw new ArgumentException($"{owner} can be Cranked without working or wearing down, or explodes with a negative blast.");
        }
    }

    private static void ValidateBlast(BlastRecord? blast, string owner)
    {
        if (blast != null && !(blast is { Radius: > 0f, ScatterChance: >= 0f and <= 1f, ScatterDistance: >= 0f }))
        {
            throw new ArgumentException($"{owner} fires shots that burst with no radius, or scatter by an impossible chance or distance.");
        }
    }

    private static void ValidateHalfPlaces(UnitRecord unit)
    {
        if (unit.HalfPlaces <= 0)
        {
            throw new ArgumentException($"Unit \"{unit.Id}\" takes no part of the Unit cap.");
        }
    }
}
