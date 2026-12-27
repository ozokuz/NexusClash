using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Roads;

/// <summary>The Tracks among the roads (<see cref="RoadKind.Track"/>), and for how long nobody has used each cell of them.</summary>
public sealed partial class RoadNetwork
{
    private readonly SortedDictionary<int, int> _tracks = [];
    private readonly List<int> _overgrown = [];

    internal bool HasTracks => _tracks.Count > 0;

    /// <summary>Notes that somebody is on <paramref name="cell"/>, which may have any road or none.</summary>
    internal void NoteUse(int cell)
    {
        if (At(cell).Kind == RoadKind.Track)
        {
            _tracks[cell] = 0;
        }
    }

    /// <summary>Lets <paramref name="ticks"/> pass for every Track. When <paramref name="isTimeToGo"/>, all go together that were unused for <paramref name="lasts"/> ticks, as each change of the roads costs everyone a look.</summary>
    internal void AgeTracks(int ticks, int lasts, bool isTimeToGo)
    {
        _overgrown.Clear();
        _overgrown.AddRange(_tracks.Keys);
        foreach (int cell in _overgrown)
        {
            int unused = _tracks[cell] + ticks;
            _tracks[cell] = unused;
            if (isTimeToGo && unused >= lasts)
            {
                Set(cell, default);
            }
        }
    }

    private void NoteTrack(int cell, RoadCell road)
    {
        if (road.Kind == RoadKind.Track)
        {
            _tracks[cell] = 0;
        }
        else
        {
            _tracks.Remove(cell);
        }
    }

    private void WalkTracks(IStateWalker walker)
    {
        if (Rules.Track == null)
        {
            return;
        }

        int count = _tracks.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _tracks.Clear();
        }

        KeyValuePair<int, int>[] kept = walker.IsReading ? new KeyValuePair<int, int>[count] : [.. _tracks];
        foreach ((int at, int before) in kept)
        {
            int cell = at;
            int unused = before;
            walker.Walk(ref cell);
            walker.Walk(ref unused);
            if (walker.IsReading)
            {
                _tracks[cell] = unused;
            }
        }
    }
}
