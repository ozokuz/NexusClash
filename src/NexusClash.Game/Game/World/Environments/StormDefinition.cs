using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Weather;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored Storm of an Environment: its name, how it grows and the Hazards it brings.</summary>
[GlobalClass]
public sealed partial class StormDefinition : Resource
{
    /// <summary>What the Omen calls it.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>The strength of the first one, what each later one adds, and the most it gets to, in percent.</summary>
    [Export] public int FirstPercent { get; set; }
    [Export] public int StepPercent { get; set; }
    [Export] public int MostPercent { get; set; }

    [Export] public HazardDefinition[] Hazards { get; set; } = [];

    /// <summary>After how many Storms the turns of the Hazards begin again; 1 when all come every time.</summary>
    [Export] public int Round { get; set; } = 1;

    /// <summary>True when its Omen doesn't say which Hazards come.</summary>
    [Export] public bool IsSilent { get; set; }

    /// <summary>What the light and the air of the Map are like in its Omen, and in the Storm itself at its strongest. They change nothing of how a match plays.</summary>
    [Export] public ShockLook? OmenLook { get; set; }
    [Export] public ShockLook? StormLook { get; set; }

    /// <summary>The Hazards of Storm number <paramref name="number"/>, from 1: those whose turn it is, and none for 0, which stands for one that nobody knows yet.</summary>
    public IEnumerable<HazardDefinition> HazardsOf(int number) =>
        number == 0 ? [] : Hazards.Where(hazard => hazard.Turns.Length == 0 || Array.IndexOf(hazard.Turns, ((Math.Max(1, number) - 1) % Math.Max(1, Round)) + 1) >= 0);

    /// <summary>What Storm number <paramref name="number"/> is called: after the Hazard that has its turn in it, or as all of them are.</summary>
    public string NameOf(int number) => TurnOf(number)?.DisplayName ?? DisplayName;

    /// <summary>True when Storm number <paramref name="number"/> closes ground and harms nobody who is merely outside. False while nobody knows what it brings.</summary>
    public bool SparesOutside(int number)
    {
        HazardRecord[] hazards = [.. HazardsOf(number).Select(hazard => hazard.ToRecord())];
        return hazards.Any(hazard => hazard.OnlyTakesGround) && hazards.All(hazard => hazard.IsHarmless || hazard.OnlyTakesGround);
    }

    /// <summary>What the Hazard that burns out networks is called; null when none does.</summary>
    public string? SurgeName => Hazards.FirstOrDefault(hazard => hazard.SurgeEverySeconds > 0)?.DisplayName;

    /// <summary>Its sign in the HUD.</summary>
    public StormSign SignOf(int number) => TurnOf(number)?.Sign ?? StormSign.Cloud;

    /// <summary>What the light and the air are like in <paramref name="phase"/> of that Storm; null for the usual.</summary>
    public ShockLook? LookOf(WeatherPhase phase, int number) => phase switch
    {
        WeatherPhase.Omen => TurnOf(number)?.OmenLook ?? OmenLook,
        WeatherPhase.Storm => TurnOf(number)?.StormLook ?? StormLook,
        _ => null,
    };

    private HazardDefinition? TurnOf(int number) => HazardsOf(number).FirstOrDefault(hazard => hazard.Turns.Length > 0);

    public StormRecord ToRecord() => new()
    {
        FirstPercent = FirstPercent,
        StepPercent = StepPercent,
        MostPercent = MostPercent,
        Round = Round,
        IsSilent = IsSilent,
        Hazards = [.. Hazards.Select(hazard => hazard.ToRecord())],
    };
}
