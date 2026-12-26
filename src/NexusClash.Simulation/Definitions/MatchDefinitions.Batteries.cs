using System;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Batteries in the definitions: a Match mode has them for all Units whose data says so, or for none.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>These definitions with a Charging Station for each Faction that has one, or without any battery in a <paramref name="mode"/> that has none.</summary>
    private MatchDefinitions WithBatteriesOf(MatchModeRecord mode)
    {
        bool has = mode.Batteries != null;
        if (has ? Factions.All(faction => faction.Power?.ChargingStation == null) : Units.All(unit => unit.Battery == null))
        {
            return this;
        }

        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            has ? Units : [.. Units.Select(unit => unit with { Battery = null })],
            Buildings,
            Recipes,
            has ? [.. Factions.Select(faction => faction.Power?.ChargingStation is DefinitionId station ? faction with { Buildings = [.. faction.Buildings.Union([station])] } : faction)] : Factions,
            Modes,
            Environments);
    }

    /// <summary>
    /// How far from a building where it can charge a Unit of <paramref name="faction"/> may turn low, with a load and off the road, and still get
    /// there: that of the Unit with the shortest reach. 0 in a <paramref name="mode"/> without batteries. It is what a player is shown; a Unit itself measures its real way.
    /// </summary>
    public float ChargeReachOf(FactionRecord faction, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(faction);
        ArgumentNullException.ThrowIfNull(mode);
        if (mode.Batteries is not BatteriesRecord rules || faction.Power?.ChargingStation == null)
        {
            return 0f;
        }

        float reach = float.PositiveInfinity;
        foreach (UnitRecord unit in Units)
        {
            if (unit.Battery is BatteryRecord battery)
            {
                float seconds = battery.WorkSeconds * rules.LowPerMille / 1000f / rules.LoadFactor;
                reach = SimMath.Min(reach, seconds * unit.Speed * (faction.Roads?.OffRoadSpeed ?? 1f) / rules.DetourFactor);
            }
        }

        return float.IsPositiveInfinity(reach) ? 0f : reach;
    }

    private static void ValidateCharging(BuildingRecord building)
    {
        if (building.Charging is { } charging && charging is not { Pads: > 0, Seconds: > 0f, PadSpacing: >= 0f })
        {
            throw new ArgumentException($"building \"{building.Id}\" charges nobody, or in no time.");
        }
    }

    private static void ValidateBattery(UnitRecord unit)
    {
        // What is worked out from it has to fit into whole numbers.
        if (unit.Battery is { } battery && battery is not { WorkSeconds: > 0 and <= 3600, IdleSeconds: > 0 and <= 3600 })
        {
            throw new ArgumentException($"Unit \"{unit.Id}\" has a battery that lasts no time, or over an hour.");
        }
    }

    private void ValidateBatteries(FactionRecord faction, string owner)
    {
        // Definitions narrowed for a mode without that rule may not have it.
        if (faction.Power?.ChargingStation is DefinitionId station && Modes.Any(mode => mode.Batteries != null))
        {
            RequireBuilding(station, owner);
            if (GetBuilding(station).Charging == null)
            {
                throw new ArgumentException($"{owner} charges at \"{station}\", which has no pads.");
            }
        }
    }

    private void ValidateBatteries(MatchModeRecord mode)
    {
        if (mode.Batteries is not BatteriesRecord batteries)
        {
            return;
        }

        string owner = $"The batteries of Match mode \"{mode.Id}\"";
        RequireGoods(batteries.Prize, owner);
        if (mode.Stores == null)
        {
            throw new ArgumentException($"{owner} need Depots, which a flat Unit is carried to.");
        }

        if (batteries is not { UrgentPerMille: > 0, LowPerMille: < 1000, LoadFactor: >= 1, GiftPerMille: > 0 and < 1000, LookSeconds: > 0f, PushSeconds: > 0f, CarrySpeed: > 0f and <= 1f, DetourFactor: >= 1f }
            || batteries is not { HelpPerMille: > 0, HelpReach: > 0f, Carriers: > 0, PushCells: > 0, SlideSpeed: > 0f, StationReach: > 0f, WaitFromCells: > 0, StationsTried: > 0 } || batteries.WaitToCells < batteries.WaitFromCells
            || batteries.UrgentPerMille > batteries.LowPerMille)
        {
            throw new ArgumentException($"{owner} are never low, give or hold nothing, or take no time to push.");
        }
    }
}
