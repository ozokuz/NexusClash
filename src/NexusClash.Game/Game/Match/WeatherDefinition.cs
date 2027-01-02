using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Weather cycle of a Match mode. <see cref="WeatherRecord"/> has the rules in full; what a Storm brings is in the Environment.</summary>
[GlobalClass]
public sealed partial class WeatherDefinition : Resource
{
    /// <summary>How long the Calm, the Omen and the Storm last, in seconds.</summary>
    [Export] public int CalmSeconds { get; set; }
    [Export] public int OmenSeconds { get; set; }
    [Export] public int StormSeconds { get; set; }

    /// <summary>After how many Storms the Weather is over for the rest of the match; 0 for never.</summary>
    [Export] public int Storms { get; set; }

    /// <summary>How many people an HQ shelters.</summary>
    [Export] public int HqPlaces { get; set; }

    /// <summary>With less than this share of its HP left, in percent, a Worker in a Storm runs for a free place inside by itself, bell or not.</summary>
    [Export] public int FleePercent { get; set; }

    /// <summary>How many of the strikes to come the Omen shows.</summary>
    [Export] public int StrikesShown { get; set; }

    /// <summary>How long before the Omen its Vane shows strikes to come within <see cref="VaneMarkRadius"/> metres, in seconds.</summary>
    [Export] public int VaneMarkSeconds { get; set; }
    [Export] public float VaneMarkRadius { get; set; }

    /// <summary>How far round a Weather Vane on low ground nothing tall may grow, in metres.</summary>
    [Export] public float VaneOpenRadius { get; set; }

    /// <summary>How much longer than the straight line a way inside is taken to be, when somebody goes on until the last moment.</summary>
    [Export] public float DetourFactor { get; set; } = 1f;

    public WeatherRecord ToRecord() => new()
    {
        CalmSeconds = CalmSeconds,
        OmenSeconds = OmenSeconds,
        StormSeconds = StormSeconds,
        Storms = Storms,
        HqPlaces = HqPlaces,
        StrikesShown = StrikesShown,
        VaneMarkSeconds = VaneMarkSeconds,
        VaneMarkRadius = VaneMarkRadius,
        VaneOpenRadius = VaneOpenRadius,
        DetourFactor = DetourFactor,
        FleePercent = FleePercent,
    };
}
