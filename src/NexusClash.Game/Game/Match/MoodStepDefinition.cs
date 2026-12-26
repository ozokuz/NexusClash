using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored step of a mood: its name, and what it does (<see cref="MoodStepRecord"/>).</summary>
[GlobalClass]
public sealed partial class MoodStepDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does, for the player; its numbers in braces are filled in.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>On for one that comes only when it was due for a whole Weather cycle; until then the Side is at the step above.</summary>
    [Export] public bool AfterWholeCycle { get; set; }

    /// <summary>On when a cycle that ends at it counts as one in which nobody grumbled.</summary>
    [Export] public bool IsContent { get; set; }

    /// <summary>On when those who leave another Side for good come to one at this step.</summary>
    [Export] public bool TakesLeavers { get; set; }

    /// <summary>How fast newcomers arrive; 0 when nobody comes.</summary>
    [Export] public float ArrivalSpeed { get; set; } = 1f;

    /// <summary>How long crews do nothing after a Storm, in seconds.</summary>
    [Export] public int LateStartSeconds { get; set; }

    /// <summary>With how many seconds to spare those with work go inside after the bell; 0 for at once.</summary>
    [Export] public int LastCallSeconds { get; set; }

    /// <summary>How many of its Units walk out, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int WalkoutPercent { get; set; }

    /// <summary>What it multiplies the speed by at which its Units work and walk.</summary>
    [Export] public float WorkSpeed { get; set; } = 1f;

    /// <summary>How many of its Units stop where they are after a whole cycle at this step, in percent; 0 when none do.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int SeizePercent { get; set; }

    /// <summary>On when its Units squeak as they move, which the player hears with the camera close.</summary>
    [Export] public bool Squeaks { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public MoodStepRecord ToRecord() => new()
    {
        AfterWholeCycle = AfterWholeCycle,
        IsContent = IsContent,
        TakesLeavers = TakesLeavers,
        ArrivalSpeed = ArrivalSpeed,
        LateStartSeconds = LateStartSeconds,
        LastCallSeconds = LastCallSeconds,
        WalkoutPercent = WalkoutPercent,
        WorkSpeed = WorkSpeed,
        SeizePercent = SeizePercent,
    };
}
