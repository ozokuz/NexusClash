using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>
/// The Host's side of the snapshots: remembers which Deposits each Guest was sent last, and sends it only what is different in its next view. One
/// it knows nothing of, as it is new, came back or was forgotten, gets all that its view holds. As every change is the difference between two views
/// of the Guest's own Team, nothing out of its sight is in it, and it doesn't matter why they differ: also a restored match or a lifted fog.
/// </summary>
public sealed class SnapshotOutbox
{
    private readonly Dictionary<ulong, SentDeposits> _sent = [];
    private readonly List<Payload> _round = [];
    private int _number;

    /// <summary>Bytes for whoever has <paramref name="Before"/> and is due <paramref name="View"/>.</summary>
    private sealed record Payload(MatchView View, SentDeposits? Before, SentDeposits After, byte[] Bytes);

    /// <summary>Begins the next snapshot for all of <paramref name="guests"/>, and forgets those that are not among them.</summary>
    public void Begin(IEnumerable<ulong> guests)
    {
        _number++;
        _round.Clear();
        foreach (ulong gone in _sent.Keys.Except(guests).ToArray())
        {
            _sent.Remove(gone);
        }
    }

    /// <summary>The bytes to send <paramref name="guest"/> now, once for each <see cref="Begin"/>. Guests of one view that have the same share them.</summary>
    public byte[] Next(ulong guest, MatchView view, IReadOnlyCollection<TickEvent> events)
    {
        SentDeposits? before = _sent.GetValueOrDefault(guest);
        Payload? payload = _round.Find(made => ReferenceEquals(made.View, view) && ReferenceEquals(made.Before, before));
        if (payload == null)
        {
            SentDeposits after = _round.Find(made => ReferenceEquals(made.View, view))?.After ?? new SentDeposits(_number, view.Deposits);
            payload = new Payload(view, before, after, MatchSnapshot.Encode(view, events, before, _number));
            _round.Add(payload);
        }

        _sent[guest] = payload.After;
        return payload.Bytes;
    }

    /// <summary>Has <paramref name="guest"/>, which missed a snapshot, be sent everything next.</summary>
    public void Forget(ulong guest) => _sent.Remove(guest);

    /// <summary>Forgets every Guest, for another match.</summary>
    public void Clear()
    {
        _sent.Clear();
        _round.Clear();
    }
}
