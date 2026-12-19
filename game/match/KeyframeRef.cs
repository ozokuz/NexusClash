using Godot;

namespace NexusClash.Match;

/// <summary>
/// How a keyframe (ADR 0009) points at another entity: by NetId while it is live in the match, or
/// as the very object once it is gone (dead, freed or never registered), because the simulation
/// still holds and hashes such stale references and restoring must give them back unchanged.
/// </summary>
internal readonly record struct KeyframeRef(int NetId, GodotObject? Gone);
