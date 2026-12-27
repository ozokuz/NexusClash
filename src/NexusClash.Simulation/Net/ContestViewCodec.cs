using System;
using System.Collections.Immutable;
using System.IO;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The contests of Map events as they look, on the wire and in Keyframes. A new kind of contest gets a line at the end of <see cref="_kinds"/>.</summary>
internal static class ContestViewCodec
{
    private sealed record Kind(Type View, Func<IStateWalker, ContestView?, ContestView> Walk);

    private static readonly ImmutableArray<Kind> _kinds =
    [
        Of<FillHoldsView>(FillHoldsView.Walk),
        Of<HoldLeastView>(HoldLeastView.Walk),
        Of<PlantStakesView>(PlantStakesView.Walk),
        Of<SealedBidView>(SealedBidView.Walk),
        Of<LowestOfferView>(LowestOfferView.Walk),
        Of<ShowInSecretView>(ShowInSecretView.Walk),
        Of<KeepSilentView>(KeepSilentView.Walk),
        Of<LeadBeastsView>(LeadBeastsView.Walk),
        Of<EmptyRowsView>(EmptyRowsView.Walk),
        Of<ShareWorkView>(ShareWorkView.Walk),
        Of<FieldView>(FieldView.Walk),
    ];

    public static void Write(PacketWriter writer, ContestView contest) => Walk(new PacketWritingWalker(writer), contest);

    public static ContestView Read(PacketReader reader) => Walk(new PacketReadingWalker(reader), null);

    /// <summary>Walks <paramref name="contest"/>, which is null only when reading, and returns it as it was read.</summary>
    public static ContestView Walk(IStateWalker walker, ContestView? contest)
    {
        int kind = 0;
        while (contest != null && kind < _kinds.Length && _kinds[kind].View != contest.GetType())
        {
            kind++;
        }

        if (kind == _kinds.Length)
        {
            throw new ArgumentException($"No wire form for {contest?.GetType().Name}.", nameof(contest));
        }

        walker.Walk(ref kind);
        return kind >= 0 && kind < _kinds.Length ? _kinds[kind].Walk(walker, contest) : throw new InvalidDataException("No such kind of contest.");
    }

    private static Kind Of<T>(Func<IStateWalker, T?, T> walk)
        where T : ContestView => new(typeof(T), (walker, view) => walk(walker, (T?)view));
}
