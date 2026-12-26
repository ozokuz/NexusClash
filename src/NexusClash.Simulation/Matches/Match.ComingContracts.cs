using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The contracts the board will put up next, drawn early while a Side has a head start (Match.HeadStarts.cs). When the board fills follows from what is on it: when it opens, when the wait after a
/// signature is over, or when an open offer runs out. Only the next time is ever known.
/// </summary>
public sealed partial class Match
{
    private readonly List<ComingContract> _comingContracts = new();

    /// <summary>The next contracts, as far as the Seat of <paramref name="seat"/> has heard of them; a Spectator, null, knows all that are drawn.</summary>
    internal ValueList<ComingContract> ContractsComingFor(SideId? seat) => [.. _comingContracts.FindAll(contract => SeatHasHeardOf(seat, contract.ComesAt))];

    /// <summary>Draws what the board puts up next once somebody may hear of it, and keeps its time right.</summary>
    private void DrawComingContracts(ContractsRecord rules)
    {
        long headStart = LongestHeadStart();
        if (headStart == 0 && _comingContracts.Count == 0)
        {
            return;
        }

        (long at, int count) = NextFillOf(rules);
        if (at - _tick <= headStart)
        {
            DefinitionId[] goods = _comingContracts.Count < count ? GoodsForContracts(rules) : [];
            while (_comingContracts.Count < count && goods.Length > 0)
            {
                _comingContracts.Add(DrawContract(rules, goods));
            }
        }

        for (int i = 0; i < _comingContracts.Count; i++)
        {
            // Those too many now wait for the time after that.
            _comingContracts[i] = _comingContracts[i] with { ComesAt = i < count ? at : long.MaxValue };
        }
    }

    /// <summary>The next tick in which the board puts something up as things stand, and how many.</summary>
    private (long At, int Count) NextFillOf(ContractsRecord rules)
    {
        long opensAt = TicksOf(rules.OpensAtSeconds);
        if (_tick < opensAt)
        {
            return (opensAt, rules.Offers);
        }

        long firstGone = long.MaxValue;
        int open = 0;
        foreach (Contract contract in _contracts)
        {
            if (contract.Side == null)
            {
                open++;
                firstGone = SimMath.Min(firstGone, GoneAt(contract));
            }
        }

        long at = SimMath.Max(open < rules.Offers ? _tick + 1 : firstGone, _boardFillsAt);
        foreach (Contract contract in _contracts)
        {
            open -= contract.Side == null && GoneAt(contract) <= at ? 1 : 0;
        }

        return (at, rules.Offers - open);

        long GoneAt(Contract contract) => contract.DueAt - TicksOf(rules.LastCallSeconds);
    }

    private void WalkComingContracts(IStateWalker walker)
    {
        if (PatentRules != null)
        {
            WalkList<ComingContract>(walker, _comingContracts, contract => ComingContract.Walk(walker, contract));
        }
    }
}
