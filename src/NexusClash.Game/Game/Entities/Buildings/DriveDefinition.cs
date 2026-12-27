using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of how a building drives those beside it; <see cref="DriveRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class DriveDefinition : Resource
{
    /// <summary>How far away a building may stand that it drives, in cells; 0 for one that touches it.</summary>
    [Export] public int ReachCells { get; set; }

    /// <summary>How many it drives at most; 0 for all there are.</summary>
    [Export] public int MaxDriven { get; set; }

    [ExportGroup("What turns it")]

    /// <summary>The Good of the Deposits whose water turns it; empty for none.</summary>
    [Export] public string WaterFrom { get; set; } = string.Empty;

    /// <summary>The Good of the Deposits whose steam turns it; empty for none.</summary>
    [Export] public string SteamFrom { get; set; } = string.Empty;

    /// <summary>True when the wind above a Cliff turns it.</summary>
    [Export] public bool TurnsInWind { get; set; }

    /// <summary>How close to that it has to stand, in cells.</summary>
    [Export] public int SpotReachCells { get; set; }

    [ExportGroup("In a Storm")]

    /// <summary>How often it hurts itself and its neighbours unless it is locked, in seconds; 0 for one without a lock.</summary>
    [Export] public int WildEverySeconds { get; set; }

    [Export] public int WildDamage { get; set; }

    /// <summary>In metres from its edge.</summary>
    [Export] public float WildRadius { get; set; }

    [ExportGroup("Pressure")]

    /// <summary>How long the pressure takes to the end of the gauge; 0 for one without pressure.</summary>
    [Export] public int RiseSeconds { get; set; }

    /// <summary>Where on the gauge the red begins, in percent.</summary>
    [Export] public int RedPercent { get; set; }

    /// <summary>How fast everything goes there, in percent.</summary>
    [Export] public int RedSpeedPercent { get; set; }

    /// <summary>After how long there it may crack, each time anew, in seconds.</summary>
    [Export] public int CrackEverySeconds { get; set; }

    /// <summary>How likely it does then, in thousandths.</summary>
    [Export] public int CracksPerMille { get; set; }

    [Export] public int CrackSeconds { get; set; }

    public DriveRecord ToRecord() => new()
    {
        ReachCells = ReachCells,
        MaxDriven = MaxDriven,
        Spots = [.. Spots()],
        SpotReachCells = SpotReachCells,
        Runaway = WildEverySeconds > 0 ? new RunawayRecord(WildEverySeconds, WildDamage, WildRadius) : null,
        Pressure = RiseSeconds > 0 ? new PressureRecord(RiseSeconds, RedPercent, RedSpeedPercent, CrackEverySeconds, CracksPerMille, CrackSeconds) : null,
    };

    private IEnumerable<DriveSpotRecord> Spots()
    {
        if (WaterFrom.Length > 0)
        {
            yield return new DriveSpotRecord(DriveSpot.Water, new DefinitionId(WaterFrom));
        }

        if (SteamFrom.Length > 0)
        {
            yield return new DriveSpotRecord(DriveSpot.Steam, new DefinitionId(SteamFrom));
        }

        if (TurnsInWind)
        {
            yield return new DriveSpotRecord(DriveSpot.Wind, null);
        }
    }
}
