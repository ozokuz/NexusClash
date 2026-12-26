using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored rules of Survey parties. <see cref="GladeSurveyRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class GladeSurveyDefinition : Resource
{
    /// <summary>When the first Glade is called, in seconds.</summary>
    [Export] public int FirstSeconds { get; set; }

    /// <summary>From one call to the next, in seconds.</summary>
    [Export] public int EverySeconds { get; set; }

    /// <summary>How long before the call everybody hears of it, in seconds.</summary>
    [Export] public int NoticeSeconds { get; set; }

    /// <summary>Until when after the call a party can arrive, in seconds.</summary>
    [Export] public int StaySeconds { get; set; }

    /// <summary>How long the first party takes to open it, in seconds.</summary>
    [Export] public int OpenSeconds { get; set; }

    /// <summary>How long a party has to choose, in seconds.</summary>
    [Export] public int TurnSeconds { get; set; }

    /// <summary>How many parties get to choose.</summary>
    [Export] public int MostAnswers { get; set; } = 1;

    /// <summary>The most Goods on one cart.</summary>
    [Export] public int CartLoad { get; set; }

    /// <summary>How far a call and its notice stay from other news, in seconds.</summary>
    [Export] public int QuietSeconds { get; set; }

    /// <summary>How long before the Closing Bell the last one is over, in seconds.</summary>
    [Export] public int ClearBeforeBellSeconds { get; set; }

    public GladeSurveyRecord ToRecord() => new()
    {
        FirstSeconds = FirstSeconds,
        EverySeconds = EverySeconds,
        NoticeSeconds = NoticeSeconds,
        StaySeconds = StaySeconds,
        OpenSeconds = OpenSeconds,
        TurnSeconds = TurnSeconds,
        MostAnswers = MostAnswers,
        CartLoad = CartLoad,
        QuietSeconds = QuietSeconds,
        ClearBeforeBellSeconds = ClearBeforeBellSeconds,
    };
}
