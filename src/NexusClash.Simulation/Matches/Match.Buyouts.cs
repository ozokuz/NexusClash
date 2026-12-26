using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Final Calls, buyouts and the Closing Bell, in a Match mode that has them (<see cref="BuyoutRecord"/>). As soon as a rival Team holds enough Shares of a Side a Final Call
/// starts, and it stops as soon as the Team doesn't. One that runs out makes the Side a Branch of its buyer (<see cref="OwnerOf"/>). Of several that run out in
/// one tick the one that started first goes first, and what it changes counts for the next: a buyer that is bought buys nobody.
/// </summary>
public sealed partial class Match
{
    /// <summary>The Final Calls that are running, in the order they started.</summary>
    private readonly List<FinalCall> _finalCalls = new();
    private readonly List<Buyout> _buyouts = new();

    /// <summary>How many Final Calls on each Side another Team stopped so far, by <see cref="SideId"/>.</summary>
    private readonly int[] _stoppedCalls = new int[SideIds.All.Count];

    /// <summary>What was left of the shortest Final Call on each Side when it was stopped, in ticks, by <see cref="SideId"/>; 0 before one was.</summary>
    private readonly long[] _callTicksLeft = new long[SideIds.All.Count];

    /// <summary>The rules for buyouts; null in a mode without them.</summary>
    private BuyoutRecord? BuyoutRules => Mode.Economy?.Buyouts;

    /// <summary>The Final Calls that are running, in the order they started.</summary>
    public IReadOnlyList<FinalCall> FinalCalls => _finalCalls;

    /// <summary>Who was bought out so far, in order.</summary>
    public IReadOnlyList<Buyout> Buyouts => _buyouts;

    /// <summary>The tick after which the Closing Bell ends the match; null in a mode without one.</summary>
    public long? ClosingBellTick => BuyoutRules is BuyoutRecord rules ? (long)rules.ClosingBellSeconds * TickRate.TicksPerSecond : null;

    /// <summary>How long a Final Call on <paramref name="side"/> lasts that starts now. Each one stopped makes the next shorter, down to a least time, and what is left of a shortest one
    /// is all the next gets: to stop one costs next to nothing for a Side worth nothing, and could go on for ever.</summary>
    private long FinalCallTicks(BuyoutRecord rules, SideId side)
    {
        if (_callTicksLeft[(int)side] > 0)
        {
            return _callTicksLeft[(int)side];
        }

        long first = TickRate.TicksPerSecond * (long)(MatchFormats.IsFreeForAll(Settings.Format) ? rules.FinalCallSeconds : rules.TwoTeamFinalCallSeconds);
        long least = SimMath.Min(first, TickRate.TicksPerSecond * (long)rules.LeastFinalCallSeconds);
        long ticks = first;
        for (int i = 0; i < _stoppedCalls[(int)side] && ticks > least; i++)
        {
            ticks = ticks * rules.NextCallPerMille / 1000;
        }

        return SimMath.Max(least, ticks);
    }

    /// <summary>Notes that another Team stopped <paramref name="call"/>. One of the least length has the next go on where it ended, always by a tick at least.</summary>
    private void NoteStopped(BuyoutRecord rules, FinalCall call)
    {
        long length = FinalCallTicks(rules, call.Side);
        if (length <= TickRate.TicksPerSecond * (long)rules.LeastFinalCallSeconds)
        {
            _callTicksLeft[(int)call.Side] = SimMath.Max(1, SimMath.Min(call.EndsAt - _tick, length - 1));
        }

        _stoppedCalls[(int)call.Side]++;
    }

    /// <summary>
    /// Starts and stops Final Calls by who holds what now. It runs after every trade in Shares, not once a tick, so that a Share taken away and taken back
    /// in one tick starts the clock anew. Only one that ends because <paramref name="taker"/> of another Team got a Share makes the next shorter: a buyer
    /// can't hurry itself by giving one up.
    /// </summary>
    private void CheckFinalCalls(SideId? taker = null)
    {
        if (BuyoutRules is not BuyoutRecord rules)
        {
            return;
        }

        foreach (SideShares shares in _shares)
        {
            SideId side = shares.Side;
            SideId? buyer = BuyerOf(shares, rules);
            int index = _finalCalls.FindIndex(call => call.Side == side);
            if (index >= 0)
            {
                FinalCall running = _finalCalls[index];
                if (buyer is SideId same && AreAllies(same, running.Buyer) && !IsBranch(running.Buyer))
                {
                    // Partners may pass the lead between them without losing time.
                    _finalCalls[index] = running with { Buyer = same };
                    continue;
                }

                _finalCalls.RemoveAt(index);
                if (taker is SideId other && !MatchFormats.AreAllies(Settings.Format, other, running.Buyer))
                {
                    NoteStopped(rules, running);
                }

                _tickEvents.Add(new FinalCallStopped(_tick, side, Vector3.Zero, running.Buyer));
            }

            if (buyer is SideId next)
            {
                FinalCall started = new(side, next, _tick + FinalCallTicks(rules, side));
                _finalCalls.Add(started);
                _tickEvents.Add(new FinalCallStarted(_tick, side, Vector3.Zero, next, started.EndsAt));
            }
        }
    }

    /// <summary>The Side that would get the one of <paramref name="shares"/> now: of the Team that holds enough of them the partner with the most, the first Seat of two alike.</summary>
    private SideId? BuyerOf(SideShares shares, BuyoutRecord rules)
    {
        if (IsDefeated(shares.Side) || IsBranch(shares.Side))
        {
            return null;
        }

        foreach (SideId first in _sides)
        {
            IReadOnlyList<SideId> team = MatchFormats.AlliesOf(Settings.Format, first);
            if (team[0] == first && !team.Contains(shares.Side) && team.Sum(partner => shares.HeldBy(partner)) >= rules.SharesNeeded)
            {
                return team.MaxBy(partner => shares.HeldBy(partner));
            }
        }

        return null;
    }

    /// <summary>Completes the Final Calls that run out with this tick, then rings the Closing Bell when it is time. The last thing the economy does in a tick.</summary>
    private void TickBuyouts()
    {
        if (BuyoutRules == null || _outcome.IsOver)
        {
            return;
        }

        HoldFinalCalls();
        List<SideId> bought = new();
        while (_finalCalls.FindIndex(call => _tick + 1 >= call.EndsAt) is >= 0 and int index)
        {
            bought.Add(_finalCalls[index].Side);
            BuyOut(_finalCalls[index]);
        }

        bool bell = _tick + 1 >= ClosingBellTick;
        if (bell)
        {
            UpdateWorths();
        }

        if (bell || bought.Count > 0)
        {
            EvaluateVictory(bought, bell);
        }
    }

    /// <summary>
    /// Completes <paramref name="call"/>: everybody else who holds Shares of the Side gets the plain price for them from the buyer, whether or not it has the Credits. Then the buyer has
    /// all ten, the Shares the Side held in others, its Credits or its Debt, its Claims and its Branches. No Credits are made or lost, and no Share.
    /// </summary>
    private void BuyOut(FinalCall call)
    {
        (SideId side, SideId buyer, _) = call;
        _finalCalls.Remove(call);
        SideShares shares = SharesOf(side)!;
        SideBooks purse = BooksOf(buyer)!;
        List<SideId> group = GroupOf(side);
        EndDealsOf(group);
        EndCardsOn(side);
        Credits plain = SharePricesOf(side)!.Value.Open;
        foreach (SideId holder in _sides)
        {
            if (holder != buyer && holder != side)
            {
                Credits paid = plain * shares.HeldBy(holder);
                purse.Owe(paid);
                BooksOf(holder)!.Receive(paid);
            }
        }

        foreach (SideId? holder in shares.Holders.ToArray())
        {
            shares.TryPass(holder, buyer);
        }

        foreach (SideShares others in _shares)
        {
            while (others.TryPass(side, buyer))
            {
            }
        }

        purse.TakeOver(BooksOf(side)!);
        PassSchemes(side, buyer);
        PassPatents(side, buyer);
        if (LandOf(side) is SideLand land)
        {
            LandOf(buyer)!.AddClaims(land.Claims);
            land.AddClaims(-land.Claims);
        }

        TeamId before = TeamOf(side);
        _forSale.RemoveAll(offer => group.Contains(GetBuilding(offer.Building).Side));
        _buyouts.Add(new Buyout(_tick, side, buyer));
        FindOwners();
        foreach (SideId branch in group)
        {
            Control.PassTo(branch, buyer);
        }

        MoveInWithPartner(side);
        foreach (BuildingState building in _buildings)
        {
            if (group.Contains(building.Side))
            {
                Fog.NoteNewTeam(building, before);
            }
        }

        // Nobody goes on reading the lines of a Side that is on their own Team now.
        foreach (BrokerDesk desk in _desks)
        {
            if (desk.Watched is SideId watched && AreAllies(watched, desk.Side))
            {
                desk.StopWatching();
            }
        }

        _tickEvents.Add(new SideBoughtOut(_tick, side, Vector3.Zero, buyer));
        UpdateWorths();
        CheckFinalCalls(buyer);
    }

    /// <summary>
    /// Ends what the Sides of <paramref name="group"/> have going with others before they change hands: a loan is brought back at once, a contract is off without a penalty, trades over
    /// the fence stop, its bid falls, licences end and their Workers leave the queue at a Trader.
    /// </summary>
    private void EndDealsOf(List<SideId> group)
    {
        foreach (SideId side in group)
        {
            if (DeskOf(side) is BrokerDesk desk)
            {
                if (desk.Loan is Loan loan)
                {
                    SettleLoan(desk, loan);
                }

                desk.StopWatching();
            }

            DropContractOf(side);
            _fences.RemoveAll(trade => trade.IsBetween(side));
        }

        DropBidOf(group);
        EndLicencesOf(group);
        foreach (RaceEntry entry in _racers.ToArray())
        {
            if (_unitsById.TryGetValue(entry.Unit, out UnitState? unit) && group.Contains(unit.Side))
            {
                LeaveRace(entry.Unit);
                unit.Mover.Stop(this);
            }
        }

        foreach (DeliveryErrand errand in _deliveryErrands.ToArray())
        {
            if (group.Contains(errand.Side) && _unitsById.TryGetValue(errand.Unit, out UnitState? unit))
            {
                DropDelivery(errand.Unit);
                unit.Mover.Stop(this);
            }
        }

        LeaveGlades(group);
    }

    /// <summary>
    /// Takes <paramref name="side"/>, which gives up while nobody is buying it, out of everybody's Shares: its rivals sell theirs of it at the usual price, and those it holds are open again.
    /// </summary>
    private void DissolveShares(SideId side)
    {
        if (BuyoutRules == null)
        {
            return;
        }

        EndCardsOn(side);
        SideShares own = SharesOf(side)!;
        foreach (SideId holder in _sides)
        {
            while (holder != side && own.HeldBy(holder) > 0)
            {
                BooksOf(holder)!.Receive(new Credits(SharePricesOf(side)!.Value.Sale.Hundredths * own.BoughtPerMilleOf(holder) / 1000));
                own.TryPass(holder, null);
            }
        }

        foreach (SideShares others in _shares)
        {
            while (others.Side != side && others.TryPass(side, null))
            {
            }
        }
    }

    /// <summary>Works out who owns whom from the buyouts so far.</summary>
    private void FindOwners()
    {
        for (int i = 0; i < _owners.Length; i++)
        {
            _owners[i] = (SideId)i;
        }

        foreach (Buyout buyout in _buyouts)
        {
            for (int i = 0; i < _owners.Length; i++)
            {
                _owners[i] = _owners[i] == buyout.Side ? buyout.Buyer : _owners[i];
            }
        }
    }

    /// <summary>The Final Calls and the buyouts, from which the owners follow. Nothing at all in a mode without them.</summary>
    private void WalkBuyouts(IStateWalker walker)
    {
        if (BuyoutRules == null)
        {
            return;
        }

        WalkList(walker, _finalCalls, call => FinalCall.Walk(walker, call));
        WalkList(walker, _buyouts, buyout => Buyout.Walk(walker, buyout));
        for (int i = 0; i < _stoppedCalls.Length; i++)
        {
            walker.Walk(ref _stoppedCalls[i]);
            walker.Walk(ref _callTicksLeft[i]);
        }

        if (walker.IsReading)
        {
            FindOwners();
        }
    }
}
