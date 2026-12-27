using System;
using Godot;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about power.</summary>
public static class PowerText
{
    /// <summary>For the placing hint of a building that would use power where no Pylon reaches.</summary>
    public const string OutOfReach = "no Pylon near enough for power";

    public static string NameOf(PowerCircuit circuit) => circuit switch
    {
        PowerCircuit.Vital => "Vital",
        PowerCircuit.Work => "Work",
        PowerCircuit.Rest => "Rest",
        _ => throw new ArgumentOutOfRangeException(nameof(circuit), circuit, "Not a circuit."),
    };

    /// <summary>What <paramref name="power"/> does for the building: "Makes 50 power", "Gets 6 of 10 power, too little", "No power".</summary>
    /// <param name="isDrive">True for one that drives what stands beside it by belts, and feeds no wires.</param>
    public static string Of(BuildingPowerView power, BuildingPowerDetail detail, bool isDrive = false)
    {
        if (isDrive)
        {
            return power.Look == PowerLook.On ? "Drives what stands beside it" : "Drives nothing now";
        }

        if (detail.Makes > 0)
        {
            return power.Look == PowerLook.On ? $"Makes {detail.Makes} power" : $"Makes no power now, else {detail.Makes}";
        }

        if (detail.Room > 0)
        {
            return $"Holds {detail.Stored} of {detail.Room} power";
        }

        if (detail.Uses == 0)
        {
            return power.Look == PowerLook.On ? "Carries power" : "No power on its wires";
        }

        return power.Look switch
        {
            PowerLook.On => $"Uses {detail.Uses} power while it works",
            PowerLook.Dim => $"Gets only {detail.Percent}% of the {detail.Uses} power it uses",
            _ => detail.NeedsPower ? "No power, so it stands still" : "No power: people do all the work",
        };
    }

    /// <summary>What everything the building hangs together with makes and uses; empty for one that hangs on nothing.</summary>
    public static string OfNetwork(PowerTotalsView? island) => island == null
        ? "Hangs on no Pylon"
        : $"Its wires: {island.Made} made, {(island.IsShort ? $"{island.Used} of {island.Wanted}" : island.Used)} used{(island.Room > 0 ? $", {island.Stored} of {island.Room} stored" : string.Empty)}";

    /// <summary>How far the cold start of a Generator is; empty without one.</summary>
    public static string OfColdStart(ColdStartView? start) => start switch
    {
        null => string.Empty,
        { Workers: 0, Coming: 0 } => "Its fire is out: right-click it with Workers to turn its wheel",
        { Workers: 0 } => $"Its fire is out: {start.Coming} coming to turn its wheel",
        _ => $"{start.Workers} turning its wheel, {Mathf.CeilToInt(start.SecondsLeft)} s left{(start.Coming > 0 ? $", {start.Coming} more coming" : string.Empty)}",
    };

    /// <summary>For the placing hint of a Pylon: what it would hang on and feed.</summary>
    public static string Reaches(PylonReach reach)
    {
        string joined = reach.Joined.Count == 0 ? "joins no other Pylon" : reach.Joined.Count == 1 ? "1 wire" : $"{reach.Joined.Count} wires";
        return $"{joined}, feeds {(reach.Fed.Count == 1 ? "1 building" : $"{reach.Fed.Count} buildings")}";
    }
}
