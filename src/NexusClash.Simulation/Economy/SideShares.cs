using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// Who holds each of the <see cref="Total"/> Shares of one Side, and how long each buyer has to wait for the next. Everybody may know all of it.
/// A Share only ever passes from one holder to the next (<see cref="TryPass"/>), so there are always as many.
/// </summary>
public sealed class SideShares
{
    /// <summary>How many Shares a Side is split into.</summary>
    public const int Total = 10;

    private const int All = 1000;

    /// <summary>The holder of each Share, null for an open one.</summary>
    private readonly SideId?[] _holders = new SideId?[Total];

    /// <summary>Whether a gentleman bought each Share, so that only its holder and Spectators know whose it is.</summary>
    private readonly bool[] _isDisguised = new bool[Total];

    /// <summary>What part of its plain price each Share was bought for while a card lowered that, in thousandths; all of it for any other. It brings no more than that part when it is sold.</summary>
    private readonly int[] _boughtPerMille = new int[Total];

    /// <summary>For each Side in Seat order, the first tick it may buy another of these in.</summary>
    private readonly long[] _nextPurchase;

    internal SideShares(SideId side, int own, int sides)
    {
        Side = side;
        _nextPurchase = new long[sides];
        Array.Fill(_holders, side, 0, own);
        Array.Fill(_boughtPerMille, All);
    }

    /// <summary>The Side these are Shares of.</summary>
    public SideId Side { get; }

    /// <summary>The holder of each Share, null for an open one, in no order that means anything.</summary>
    public IReadOnlyList<SideId?> Holders => _holders;

    /// <summary>How many are open.</summary>
    public int Open => HeldBy(null);

    /// <summary>How many <paramref name="holder"/> has; null asks for the open ones.</summary>
    public int HeldBy(SideId? holder)
    {
        int count = 0;
        foreach (SideId? each in _holders)
        {
            count += each == holder ? 1 : 0;
        }

        return count;
    }

    /// <summary>The holder of each Share as everybody else knows it: <see cref="SideId.Neutral"/> for a gentleman.</summary>
    /// <param name="mayKnow">Whose Shares the viewer knows all the same.</param>
    internal SideId?[] HoldersAs(Predicate<SideId> mayKnow)
    {
        var known = new SideId?[Total];
        for (int i = 0; i < Total; i++)
        {
            known[i] = _isDisguised[i] && _holders[i] is SideId holder && !mayKnow(holder) ? SideId.Neutral : _holders[i];
        }

        return known;
    }

    /// <summary>The holder <paramref name="named"/> stands for to <paramref name="buyer"/>, <see cref="SideId.Neutral"/> for a gentleman other than its own; null when there is no Share to be had there as far as the buyer knows.</summary>
    internal SideId? FindHolder(SideId named, SideId buyer)
    {
        for (int i = 0; i < Total; i++)
        {
            if (_holders[i] is SideId holder && holder != buyer && (named == SideId.Neutral ? _isDisguised[i] : holder == named && !_isDisguised[i]))
            {
                return holder;
            }
        }

        return null;
    }

    /// <summary>Everybody knows again which Shares are <paramref name="holder"/>'s.</summary>
    internal void Show(SideId holder)
    {
        for (int i = 0; i < Total; i++)
        {
            _isDisguised[i] &= _holders[i] != holder;
        }
    }

    /// <summary>What part of the plain price the next Share <paramref name="seller"/> sells brings, in thousandths: it sells the best one first.</summary>
    internal int BoughtPerMilleOf(SideId? seller) => seller != null && FindShare(seller, null, isBest: true) is >= 0 and int index ? _boughtPerMille[index] : All;

    /// <summary>What only Schemes change, for a Match mode with them.</summary>
    internal void WalkSchemes(IStateWalker walker)
    {
        for (int i = 0; i < Total; i++)
        {
            walker.Walk(ref _isDisguised[i]);
            walker.Walk(ref _boughtPerMille[i]);
        }
    }

    /// <summary>Passes one Share from <paramref name="from"/> to <paramref name="to"/>, null for open; false when <paramref name="from"/> has none.</summary>
    /// <param name="fromDisguised">Whether it is one a gentleman holds for <paramref name="from"/>; null for whichever comes first.</param>
    /// <param name="isDisguised">Whether a gentleman takes it for <paramref name="to"/>.</param>
    /// <param name="boughtPerMille">What part of its plain price <paramref name="to"/> pays, in thousandths; null when it isn't bought and stays as it was.</param>
    internal bool TryPass(SideId? from, SideId? to, bool? fromDisguised = null, bool isDisguised = false, int? boughtPerMille = null)
    {
        int index = FindShare(from, fromDisguised, isBest: to == null);
        if (index < 0)
        {
            return false;
        }

        _holders[index] = to;
        _isDisguised[index] = isDisguised;
        _boughtPerMille[index] = to == null ? All : boughtPerMille ?? _boughtPerMille[index];
        return true;
    }

    /// <summary>The place of the first Share of <paramref name="holder"/>, or of the first that brings most when sold; below zero when it has none.</summary>
    private int FindShare(SideId? holder, bool? isDisguised, bool isBest)
    {
        int found = -1;
        for (int i = 0; i < Total; i++)
        {
            if (_holders[i] == holder && (isDisguised == null || _isDisguised[i] == isDisguised) && (found < 0 || (isBest && _boughtPerMille[i] > _boughtPerMille[found])))
            {
                found = i;
            }
        }

        return found;
    }

    /// <summary>The first tick in which the Side in seat <paramref name="seat"/> may buy another.</summary>
    internal long NextPurchaseOf(int seat) => _nextPurchase[seat];

    internal void HoldBack(int seat, long untilTick) => _nextPurchase[seat] = untilTick;

    internal void Walk(IStateWalker walker)
    {
        const int Nobody = -1;
        for (int i = 0; i < _holders.Length; i++)
        {
            int holder = (int?)_holders[i] ?? Nobody;
            walker.Walk(ref holder);
            _holders[i] = holder == Nobody ? null : (SideId)holder;
        }

        for (int i = 0; i < _nextPurchase.Length; i++)
        {
            walker.Walk(ref _nextPurchase[i]);
        }
    }
}
