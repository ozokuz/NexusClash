using System;
using System.Linq;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Definitions;

/// <summary>Power in the definitions: the checks, and each Faction's own Accumulator.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>True for a building whose recipes are fires: they burn their input and put out only power.</summary>
    public bool IsGenerator(DefinitionId building) => GetBuilding(building) is { IsAutomaticFactory: true, Power.Makes: > 0 };

    /// <summary><paramref name="buildings"/> with the Accumulator of <paramref name="faction"/> in place of the one everyone has, if it has its own.</summary>
    private static ValueList<DefinitionId> WithOwnAccumulator(FactionRecord faction, MatchModeRecord mode, ValueList<DefinitionId> buildings) =>
        mode.Power?.Accumulator is DefinitionId shared && faction.Power?.Accumulator is DefinitionId own
            ? [.. buildings.Select(building => building == shared ? own : building)]
            : buildings;

    private static void ValidatePower(BuildingRecord building)
    {
        if (building.Power is not BuildingPowerRecord power)
        {
            return;
        }

        if (power.Drive is DriveRecord drive)
        {
            bool hasBlast = !building.IsAutomaticFactory || drive.Pressure == null || drive.Pressure is { RiseSeconds: > 0, RedPercent: > 0 and <= 100, SpeedPercent: > 100, CracksPerMille: >= 0, CrackSeconds: > 0 };
            if (power is not { Makes: > 0, HasWires: false, Stores: 0 } || drive is not { ReachCells: >= 0, MaxDriven: >= 0, SpotReachCells: >= 0 } || !hasBlast
                || drive.Runaway is { EverySeconds: <= 0 } || drive.Spots.Any(spot => spot.Kind == DriveSpot.None))
            {
                throw new ArgumentException($"building \"{building.Id}\" drives others but hangs on wires, makes nothing, or has a rule that is below zero.");
            }
        }

        bool isBelowZero = power is not { Makes: >= 0, WireReach: >= 0, FeedReach: >= 0, Stores: >= 0 } || power.Uses?.Amount < 0;
        if (isBelowZero || (power.FeedReach > 0 && !power.HasWires) || (power.Uses is { Amount: > 0 } && power.Makes > 0))
        {
            throw new ArgumentException($"building \"{building.Id}\" makes, stores or uses less power than none, feeds without wires, or both makes and uses it.");
        }
    }

    private void ValidatePower(FactionRecord faction, string owner)
    {
        // Definitions narrowed for a mode without that rule may not have it.
        if (faction.Power?.Accumulator is DefinitionId own && Modes.Any(mode => mode.Power?.Accumulator != null))
        {
            RequireBuilding(own, owner);
        }
    }

    private void ValidatePower(MatchModeRecord mode)
    {
        if (mode.Power is not PowerRecord power)
        {
            return;
        }

        string owner = $"The power of Match mode \"{mode.Id}\"";
        if (mode.Stores == null)
        {
            throw new ArgumentException($"{owner} needs trays, which its fuel lies in.");
        }

        if (power is not { Machines.Amount: >= 0, Turrets.Amount: >= 0, HandsPerWorker: >= 1f, WheelWorkers: > 0, WheelSeconds: > 0f, SmokeCells: > 0, BurstRadius: >= 0f, BurstDamage: >= 0 })
        {
            throw new ArgumentException($"{owner} is below zero somewhere, or a cold start takes nobody or no time.");
        }

        if (!Enum.IsDefined(power.Machines.Circuit) || !Enum.IsDefined(power.Turrets.Circuit))
        {
            throw new ArgumentException($"{owner} names no circuit.");
        }

        if (power.Accumulator is DefinitionId accumulator)
        {
            RequireBuilding(accumulator, owner);
        }
    }
}
