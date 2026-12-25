using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored times of something that comes to the Map again and again. <see cref="EventTimesRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EventTimesDefinition : Resource
{
    /// <summary>When the first one comes, in seconds of match time.</summary>
    [Export] public int FirstAtSeconds { get; set; }

    /// <summary>How long from one to the next, in seconds.</summary>
    [Export] public int EverySeconds { get; set; }

    /// <summary>How long before it comes everybody is told where and what, in seconds. It isn't even drawn before that.</summary>
    [Export] public int NoticeSeconds { get; set; }

    /// <summary>How long it stays at most, in seconds.</summary>
    [Export] public int StaySeconds { get; set; }

    public EventTimesRecord ToRecord() => new()
    {
        FirstAtSeconds = FirstAtSeconds,
        EverySeconds = EverySeconds,
        NoticeSeconds = NoticeSeconds,
        StaySeconds = StaySeconds,
    };
}
