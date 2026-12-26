namespace NexusClash.Simulation.Views;

/// <summary>What everyone who sees a building with beds, a watch or a gate sees of the work there.</summary>
/// <param name="IsManned">True while somebody does it, or it runs by itself.</param>
/// <param name="IsLampLit">True for a Watchtower with its lamp on.</param>
/// <param name="IsShut">True while its beam keeps enemies out.</param>
/// <param name="WatchRange">How far those on watch see from there now, in metres; 0 when nobody is.</param>
public sealed record PostView(bool IsManned, bool IsLampLit = false, bool IsShut = false, float WatchRange = 0f);

/// <summary>The beam of a broken Road Gate on the ground: no road is there until somebody lays it again.</summary>
/// <param name="IsRoadAlongX">True when the road it cut runs along X, and so the beam lies along Z.</param>
public sealed record BrokenBeamView(System.Numerics.Vector3 Position, bool IsRoadAlongX);

/// <summary>What its Team knows of the beds in a building.</summary>
/// <param name="Beds">How many hurt it has room for; 0 for an HQ, where there is always some.</param>
/// <param name="Taken">How many are in one or on the way to it.</param>
/// <param name="WorkersFirst">True when its remedy goes to Workers first; null where there is none to give.</param>
public sealed record CareView(int Beds, int Taken, bool? WorkersFirst);
