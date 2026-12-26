using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>One place on the stall.</summary>
/// <param name="Offer">Names what lies there, so that nobody buys what took its place; none while it is empty.</param>
/// <param name="Scheme">The Scheme there; null while it is empty.</param>
/// <param name="FillsAt">The tick in which an empty one gets something new.</param>
public readonly record struct StallSlot(EntityId Offer, DefinitionId? Scheme, long FillsAt)
{
    internal static StallSlot Walk(IStateWalker walker, StallSlot slot)
    {
        int offer = slot.Offer.Value;
        DefinitionId? scheme = slot.Scheme;
        long fillsAt = slot.FillsAt;
        walker.Walk(ref offer);
        walker.Walk(ref scheme);
        walker.Walk(ref fillsAt);
        return new StallSlot(new EntityId(offer), scheme, fillsAt);
    }
}

/// <summary>A Scheme a Side holds.</summary>
/// <param name="Paid">What it cost, which the sender pays again when it is exposed.</param>
public readonly record struct HeldScheme(DefinitionId Scheme, Credits Paid)
{
    internal static HeldScheme Walk(IStateWalker walker, HeldScheme held)
    {
        DefinitionId scheme = held.Scheme;
        long paid = held.Paid.Hundredths;
        walker.Walk(ref scheme);
        walker.Walk(ref paid);
        return new HeldScheme(scheme, new Credits(paid));
    }
}

/// <summary>The stall that sells Schemes, and what each Side has bought there and not used yet. The stall is public; a pocket is known to its Side and to Spectators.</summary>
public sealed class BackMarket
{
    private readonly StallSlot[] _slots;
    private readonly List<HeldScheme>[] _pockets;

    internal BackMarket(int slots)
    {
        _slots = new StallSlot[slots];
        _pockets = new List<HeldScheme>[SideIds.All.Count];
        for (int i = 0; i < _pockets.Length; i++)
        {
            _pockets[i] = [];
        }
    }

    public IReadOnlyList<StallSlot> Slots => _slots;

    /// <summary>The Schemes <paramref name="side"/> holds, in the order it got them.</summary>
    internal List<HeldScheme> PocketOf(SideId side) => _pockets[(int)side];

    internal void SetSlot(int index, StallSlot slot) => _slots[index] = slot;

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = StallSlot.Walk(walker, _slots[i]);
        }

        foreach (List<HeldScheme> pocket in _pockets)
        {
            Match.WalkList(walker, pocket, held => HeldScheme.Walk(walker, held));
        }
    }
}
