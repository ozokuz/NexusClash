using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Views;

/// <summary>
/// The Weather as a viewer knows it. Everybody sees the clock; what the next Storm is like shows with the Omen, which a Side with a Weather Vane
/// gets earlier, or as soon as its Vane has a crew.
/// </summary>
/// <param name="Phase">Where the cycle is for this viewer.</param>
/// <param name="Number">The number of the Storm that is on or comes next, from 1.</param>
/// <param name="SecondsLeft">Until the Omen in the Calm, until the Storm breaks in the Omen, and until it is over in the Storm.</param>
/// <param name="PhaseSeconds">How long that phase is from its start to its end.</param>
public sealed record WeatherView(WeatherPhase Phase, int Number, float SecondsLeft, float PhaseSeconds)
{
    /// <summary>The strength of that Storm in percent of a full one; 0 while the viewer doesn't know it.</summary>
    public int Strength { get; init; }

    /// <summary>The halves of the Map in which somebody made that Storm stronger, and by how many percent of <see cref="Strength"/>; everybody knows that.</summary>
    public MapHalves WorseHalves { get; init; }

    public int WorsePercent { get; init; }

    /// <summary>True once somebody has held that Storm back.</summary>
    public bool IsHeldBack { get; init; }

    /// <summary>The strength at <paramref name="place"/>; 0 while the viewer doesn't know it.</summary>
    public int StrengthAt(Vector3 place) => WorseHalves.Contain(place) ? Strength * (100 + WorsePercent) / 100 : Strength;

    /// <summary>Where its wind blows to, as a yaw in radians; null while the viewer doesn't know it.</summary>
    public float? WindYaw { get; init; }

    /// <summary>True while roads that turn to mud are muddy.</summary>
    public bool IsMuddy { get; init; }

    /// <summary>How far everybody sees now, in percent: less while a Hazard hides the land.</summary>
    public int SightPercent { get; init; } = 100;

    /// <summary>True while the viewer doesn't know which Hazards that Storm has (<see cref="Definitions.StormRecord.IsSilent"/>).</summary>
    public bool IsUnnamed { get; init; }

    /// <summary><see cref="Number"/> for asking what that Storm is like; 0 while the viewer doesn't know that.</summary>
    public int KnownNumber => IsUnnamed ? 0 : Number;

    /// <summary>The next Storms in order, for a Side that knows them ahead of the Omen; empty for any other.</summary>
    public ValueList<ComingStormView> Coming { get; init; } = [];

    /// <summary>What the next strikes will hit as things stand, as far as the viewer knows those places: the first few in the Omen, and near its Weather Vane a little earlier.</summary>
    public ValueList<StrikeMarkView> Strikes { get; init; } = [];
}

/// <summary>A Storm that is still to come, as <see cref="WeatherView.Strength"/> and <see cref="WeatherView.WindYaw"/> say it of the next.</summary>
public sealed record ComingStormView(int Number, int Strength, float WindYaw);

/// <summary>Something a strike of the coming Storm would hit now: a building or Deposit, or bare ground when <paramref name="Target"/> is none.</summary>
/// <param name="IsGrounded">True when the strike would do it no harm.</param>
public sealed record StrikeMarkView(EntityId Target, Vector3 Place, bool IsGrounded);

/// <summary>How a Side is prepared for a Storm; only it itself, whoever gives its Orders and a Spectator know.</summary>
/// <param name="Places">How many people it has places for, those in crews aside.</param>
/// <param name="FreePlaces">How many of those nobody has yet.</param>
/// <param name="Outside">How many of its people are outside now.</param>
/// <param name="IsBellOn">True from the bell to the all-clear.</param>
public sealed record SideShelterView(int Places, int FreePlaces, int Outside, bool IsBellOn)
{
    /// <summary>Whoever is farthest from a place, while there are too few places for those outside; none otherwise.</summary>
    public EntityId Farthest { get; init; }

    /// <summary>True while it has a Weather Vane with its crew in it.</summary>
    public bool HasVane { get; init; }
}
