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

    /// <summary>How fast newcomers arrive; 0 when nobody comes.</summary>
    [Export] public float ArrivalSpeed { get; set; } = 1f;

    /// <summary>How long crews do nothing after a Storm, in seconds.</summary>
    [Export] public int LateStartSeconds { get; set; }

    /// <summary>With how many seconds to spare those with work go inside after the bell; 0 for at once.</summary>
    [Export] public int LastCallSeconds { get; set; }

    /// <summary>How many of its Units walk out, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int WalkoutPercent { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public MoodStepRecord ToRecord() => new()
    {
        ArrivalSpeed = ArrivalSpeed,
        LateStartSeconds = LateStartSeconds,
        LastCallSeconds = LastCallSeconds,
        WalkoutPercent = WalkoutPercent,
    };
}
