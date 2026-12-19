using System.Collections.Generic;
using Godot;
using NexusClash.Match;

namespace NexusClash.Entities.Robots;

public sealed partial class RobotOrderQueue
{
    /// <summary>One waiting Order in a keyframe (ADR 0009), its target by <see cref="KeyframeRef"/>.</summary>
    internal readonly record struct KeyframeEntry(MatchOrderKind Kind, Vector3 Point, KeyframeRef Target, float StoppingDistance);

    /// <summary>An Order queue in a keyframe: its waiting Orders, next first.</summary>
    internal sealed record Keyframe(IReadOnlyList<KeyframeEntry> Entries);

    internal Keyframe CaptureKeyframe(MatchController match)
    {
        var captured = new KeyframeEntry[_entries.Count];
        for (int i = 0; i < _entries.Count; i++)
        {
            QueuedOrder entry = _entries[i];
            captured[i] = new KeyframeEntry(entry.Kind, entry.Point, match.RefOf(entry.Target), entry.StoppingDistance);
        }

        return new Keyframe(captured);
    }

    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        _entries.Clear();
        foreach (KeyframeEntry entry in keyframe.Entries)
        {
            _entries.Add(new QueuedOrder(entry.Kind, entry.Point, match.Resolve<SideEntity>(entry.Target), entry.StoppingDistance));
        }
    }
}
