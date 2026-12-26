using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What people who live, fight and trade in new ways hang on a building for all to see.</summary>
public sealed partial record KnowHowView
{
    /// <summary>The number of the step on the sign of its Side's rations; null without a sign.</summary>
    public int? Rations { get; init; }

    /// <summary>How many places the cellar under it has, dug or not yet; 0 without one.</summary>
    public int CellarPlaces { get; init; }

    /// <summary>For how much longer people dig it, in seconds; 0 once it is done.</summary>
    public int DiggingSeconds { get; init; }

    /// <summary>True while the hatch is shut for a Storm: nobody gets out, even of a building that falls.</summary>
    public bool IsHatchShut { get; init; }

    /// <summary>How full a catcher is that somebody has to empty, in percent; null for any other building.</summary>
    public int? CaughtPercent { get; init; }

    /// <summary>What is in it: pieces of its Good, or power for one second.</summary>
    public int Caught { get; init; }

    /// <summary>What a crew does that strikes the ground and listens; null for any other building.</summary>
    public SoundingView? Sounding { get; init; }

    /// <summary>The Good that somebody promised there before the next Storm; null for none.</summary>
    public DefinitionId? Promised { get; init; }

    /// <summary>True for a stone on a border that somebody crossed lately, as its own Team sees it.</summary>
    public bool IsAlarmed { get; init; }

    /// <summary>For how much longer the Workers of its Side fight, in seconds, at an HQ; null while they don't.</summary>
    public int? LevySeconds { get; init; }

    /// <summary>How many fighters have a post there.</summary>
    public int Posted { get; init; }

    /// <summary>What a machine that meddles with the Weather can do; null for any other building.</summary>
    public EngineView? Engine { get; init; }

    /// <summary>What a roof on posts does; null for any other building.</summary>
    public RoofView? Roof { get; init; }

    /// <summary>How the crop of a field stands; null for any other building.</summary>
    public CropView? Crop { get; init; }

    /// <summary>True for the HQ of a colony, which has a flag of its own.</summary>
    public bool IsColony { get; init; }

    /// <summary>True when any of this stands on a sign before the building.</summary>
    public bool HasSign => Rations != null || Promised != null || LevySeconds != null || Posted > 0 || IsColony;
}

/// <summary>A machine that meddles with the Weather (<see cref="WeatherEngineRecord"/>).</summary>
/// <param name="HasPower">True while it has all the power it needs.</param>
/// <param name="Pulled">The lever its Side has pulled for the Storm that is on or comes next; null before.</param>
public sealed record EngineView(bool HasPower, Weather.WeatherLever? Pulled);

/// <summary>A roof of glass on posts (<see cref="RoofRecord"/>).</summary>
/// <param name="IsWhole">False once its glass is broken.</param>
/// <param name="HasPower">True while it has all the power it needs.</param>
public sealed record RoofView(bool IsWhole, bool HasPower);

/// <summary>A field of what grows in a Storm (<see cref="CropRecord"/>).</summary>
/// <param name="Percent">How far it has grown, of what a whole Storm gives.</param>
/// <param name="SecondsLeft">How long a ripe one still keeps; 0 for any other.</param>
public sealed record CropView(CropStage Stage, int Percent, int SecondsLeft);

/// <summary>How a crop stands. Sent over the network: append only.</summary>
public enum CropStage : byte
{
    /// <summary>In the ground, until the next Storm.</summary>
    Sown = 0,
    Growing = 1,

    /// <summary>To bring in at once.</summary>
    Ripe = 2,

    /// <summary>Nobody came in time.</summary>
    Rotten = 3,
}

/// <summary>A crew that strikes the ground and listens (<see cref="SounderRecord"/>).</summary>
/// <param name="Strikes">How often it has struck here.</param>
/// <param name="Percent">What it has done of the next strike or of the digging.</param>
/// <param name="Digs">The <see cref="BuriedDeposit.Cell"/> it digs open; null while it digs none, and for whoever isn't of its Team.</param>
/// <param name="Heard">What it has heard under the ground, nearest first; empty for whoever isn't of its Team.</param>
public sealed record SoundingView(int Strikes, int Percent, int? Digs, ValueList<BuriedDeposit> Heard);
