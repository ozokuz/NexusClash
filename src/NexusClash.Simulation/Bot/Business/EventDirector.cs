using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What a Bot does at Map events. It goes by the kind of contest, by its numbers and by how it stands on its screen, never by which event it is, and only where the prize beats the Goods and the Workers' time.
/// </summary>
internal sealed partial class EventDirector(MatchRandom random)
{
    /// <summary>One for each thing it could do at an event: when it gets round to that, or never.</summary>
    private readonly Delays<(EntityId Event, int What)> _delays = new(random);

    /// <summary>What it made up its mind about for the length of an event.</summary>
    private readonly Dictionary<(EntityId Event, int What), int> _picks = [];

    /// <summary>The Goods it needs for an event, or must not sell for one.</summary>
    private readonly Dictionary<int, int> _kept = [];

    private double _nextOrderAt;

    /// <summary>What it asks <see cref="_delays"/> and <see cref="_picks"/> about.</summary>
    private const int Heeds = 0;
    private const int Picks = 1;
    private const int Betrays = 2;
    private const int Trusts = 3;
    private const int Lasts = 4;
    private const int Offers = 1000;

    /// <summary>Has its base keep what it needs for the event, before anything is sold.</summary>
    public void Reserve(IDesk desk)
    {
        foreach ((int good, int amount) in _kept)
        {
            desk.Keep(good, amount);
        }
    }

    public void Tick(IDesk desk, IValuer values)
    {
        _kept.Clear();
        if (desk.Mode.Events is not MapEventsRecord rules || desk.View.Events is not MapEventsView events)
        {
            return;
        }

        if (events.SpareClaims > 0 && BusinessWorld.ToDouble(events.SpareClaimPrice) is double price && price < values.ClaimWorth * desk.Character.BidPerMille / 1000d && price <= desk.BasePurse)
        {
            desk.Does(MatchOrder.BuyClaim(desk.Seat));
        }

        BotDaringRecord daring = desk.Character.Daring;
        if (events.Current is not { Contest: ContestView contest } now
            || !_delays.IsDue((now.Id, Heeds), desk.Seconds, daring.LeastSeconds, daring.MostSeconds, daring.HeedPerMille))
        {
            return;
        }

        MapEventRecord record = rules.Get(now.Event);
        Call call = new(desk, values, record, now, NearestGround(desk, events, now));
        switch (contest, record.Contest)
        {
            case (FillHoldsView view, FillHolds holds):
                Fill(call, holds, view);
                break;
            case (ShareWorkView view, ShareWork work):
                Share(call, work, view);
                break;
            case (ShowInSecretView view, ShowInSecret show):
                Show(call, show, view);
                break;
            case (LowestOfferView view, LowestOffer offer):
                Offer(call, offer, view);
                break;
            case (EmptyRowsView view, EmptyRows rows):
                Empty(call, rows, view);
                break;
            case (PlantStakesView view, PlantStakes stakes):
                Hold(call, stakes, view);
                break;
            case (SealedBidView view, SealedBid lot):
                Test(call, lot, view);
                break;
            case (LeadBeastsView view, LeadBeasts herd):
                Lead(call, herd, view);
                break;
            case (HoldLeastView view, HoldLeast):
                Shed(call, view);
                break;
            case (KeepSilentView view, KeepSilent pact):
                Hush(call, pact, view);
                break;
            case (FieldView view, OfferPlots):
                Sign(call, view);
                break;
            case (FieldView view, SellPlots or SellWorkshops):
                Buy(call, view);
                break;
            case (FieldView view, LeaveTable gone):
                Fetch(call, gone, view);
                break;
            default:
                // Nothing to do there, or nothing it knows how to do.
                break;
        }
    }

    /// <summary>One open event as the Bot looks at it.</summary>
    /// <param name="Ground">Where its Workers go; null for one that is nowhere in particular.</param>
    private sealed record Call(IDesk Desk, IValuer Values, MapEventRecord Record, MapEventView Now, Vector3? Ground)
    {
        public BotDaringRecord Daring => Desk.Character.Daring;

        public double Nerve => Daring.NervePerMille / 1000d;

        /// <summary>How long a Worker walks there, in seconds.</summary>
        public double Way => Ground is Vector3 ground ? Desk.MetersTo(ground) / Desk.WorkerSpeed : 0d;

        /// <summary>What a Worker would have brought at home in <paramref name="seconds"/>.</summary>
        public double LabourOf(double seconds) => Desk.HandWorth * seconds / 60d;

        /// <summary>How many more Workers it lets itself send.</summary>
        public int FreeHands => SimMath.Min(Daring.MostHands, SimMath.Max(1, Record.RoughWorkers)) - Desk.Errands.Count;

        /// <summary>What <paramref name="amount"/> of the Good at <paramref name="good"/> cost it: what those it can spare would sell for, and what it has to pay for the rest.</summary>
        public double CostOf(int good, int amount)
        {
            int spare = SimMath.Min(amount, Desk.SpareOf(good));
            int missing = SimMath.Max(0, amount - spare);
            return missing > Desk.ShelfOf(good) ? double.PositiveInfinity : Desk.SaleOf(good, spare) + Desk.CostOf(good, missing);
        }
    }

    private static Vector3? NearestGround(IDesk desk, MapEventsView events, MapEventView now)
    {
        Vector3? nearest = null;
        double least = double.PositiveInfinity;
        foreach (int index in now.Grounds)
        {
            if (index < events.Grounds.Count && desk.MetersTo(events.Grounds[index].Position) is double meters && meters < least)
            {
                (nearest, least) = (events.Grounds[index].Position, meters);
            }
        }

        return nearest;
    }

    /// <summary>True when it is ready to give another Order there: nobody does everything at once.</summary>
    private bool IsReady(IDesk desk) => desk.Seconds >= _nextOrderAt;

    private bool Sends(Call call, Vector3 place, Func<EntityId, MatchOrder> order)
    {
        if (!IsReady(call.Desk) || !call.Desk.SendWorker(place, order))
        {
            return false;
        }

        _nextOrderAt = call.Desk.Seconds + call.Daring.PauseSeconds;
        return true;
    }

    /// <summary>Something it draws once for each event: a number from 0 up to <paramref name="end"/>.</summary>
    private int PickOf(Call call, int what, int end)
    {
        if (!_picks.TryGetValue((call.Now.Id, what), out int pick))
        {
            pick = random.Next(0, SimMath.Max(1, end));
            _picks.Add((call.Now.Id, what), pick);
        }

        // What it chose from may have grown shorter since.
        return SimMath.Min(pick, SimMath.Max(1, end) - 1);
    }

    private bool Dares(Call call, int what, int perMille) => PickOf(call, what, 1000) < perMille;

    private bool IsMine(IDesk desk, SideId? side) => side is SideId one && Ploys.HasOneTeam(desk.View, one, desk.Seat);
}
