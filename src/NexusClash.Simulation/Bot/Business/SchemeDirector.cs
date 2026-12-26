using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Buys Schemes at the Back Market, plays them where they are worth most, and answers those that hit the Bot.</summary>
internal sealed class SchemeDirector
{
    /// <summary>How much longer than it takes a Worker stands somewhere to read, in seconds, as decisions and steps are not that exact.</summary>
    private const double ReadingMargin = 1d;
    private readonly MatchRandom _random;
    private readonly Doubts _doubts;
    private readonly Ploys _ploys;
    private readonly Delays<EntityId> _answers;
    private readonly Delays<long> _rumours;
    private readonly HashSet<EntityId> _answered = [];
    private readonly List<double> _bought = [];
    private readonly Dictionary<DefinitionId, double> _heldSince = [];
    private readonly Dictionary<MatchOrder, double> _refused = [];
    private readonly HashSet<long> _sold = [];
    private readonly Dictionary<SideId, double> _visited = [];
    private double _nextPlayAt;
    private double _nextVisitAt;

    public SchemeDirector(MatchRandom random, Doubts doubts)
    {
        _random = random;
        _doubts = doubts;
        _ploys = new Ploys(doubts);
        _answers = new Delays<EntityId>(random);
        _rumours = new Delays<long>(random);
    }

    public void Tick(IDesk desk)
    {
        if (desk.Economy.Schemes is not SchemesRecord rules || desk.View.SideOf(desk.Seat)?.Pocket is not PocketView pocket)
        {
            return;
        }

        CountSold(desk);
        AnswerRumour(desk);
        LookAround(desk);
        Answer(desk, rules);
        Play(desk, rules, pocket);
        Buy(desk, rules, pocket);
    }

    /// <summary>What a Scheme costs the Bot besides its price: that again for as many as it thinks others find out.</summary>
    private static double RiskOf(IDesk desk, SchemeRecord scheme) => scheme.Tell == TellPlace.None || scheme.Card.Target is CardTargetKind.OwnBuilding or CardTargetKind.OwnSide ? 0d
        : scheme.Credits * desk.Character.TellPerMille / 1000d;

    private void Buy(IDesk desk, SchemesRecord rules, PocketView pocket)
    {
        if (desk.Seconds < desk.Character.SchemesFromSeconds || pocket.Held.Count >= SimMath.Min(desk.Character.MostSchemes, rules.MostHeld))
        {
            return;
        }

        EntityId chosen = default;
        double most = 0d;
        foreach (StallSlotView slot in desk.View.BackMarket?.Slots ?? [])
        {
            if (slot.Scheme is not DefinitionId id || rules.Find(id) is not SchemeRecord scheme || pocket.Held.Contains(id))
            {
                continue;
            }

            double price = scheme.Credits * pocket.PricePerMille / 1000d;
            if (price > desk.QuickPurse * desk.Character.SchemePursePerMille / 1000d || _ploys.BestOf(desk, scheme, IsRefused(desk)) is not Ploy ploy)
            {
                continue;
            }

            double gain = (ploy.Value * desk.Character.SchemeNervePerMille / 1000d) - price - RiskOf(desk, scheme);
            if (gain > most)
            {
                (chosen, most) = (slot.Offer, gain);
            }
        }

        if (!chosen.IsNone && desk.Does(MatchOrder.BuyScheme(desk.Seat, chosen)))
        {
            _bought.Add(desk.Seconds);
        }
    }

    private void Play(IDesk desk, SchemesRecord rules, PocketView pocket)
    {
        bool isSearched = IsSearchedSoon(desk);
        if (pocket.Held.Count == 0 || (desk.Seconds < _nextPlayAt && !isSearched))
        {
            return;
        }

        Ploy? best = null;
        foreach (DefinitionId held in pocket.Held)
        {
            if (rules.Find(held) is not SchemeRecord scheme || _ploys.BestOf(desk, scheme, IsRefused(desk)) is not Ploy ploy)
            {
                continue;
            }

            _heldSince.TryAdd(held, desk.Seconds);
            bool isHurried = isSearched || desk.Seconds - _heldSince[held] > desk.Rules.SchemeHurrySeconds;
            double least = isHurried ? RiskOf(desk, scheme) : scheme.Credits;
            if (ploy.Value * desk.Character.SchemeNervePerMille / 1000d > (isSearched ? 0d : least) && ploy.Value > (best?.Value ?? 0d))
            {
                best = ploy;
            }
        }

        if (best is Ploy chosen)
        {
            Play(desk, chosen);
        }
    }

    private void Play(IDesk desk, Ploy ploy)
    {
        CardRecord card = ploy.Scheme.Card;
        MovePrice? move = card.EffectOf<MovePrice>();
        double until = desk.Seconds + card.NoticeSeconds + card.Seconds;
        if (!desk.Does(ploy.Order))
        {
            _refused[ploy.Order] = desk.Seconds;
            return;
        }

        _heldSince.Remove(card.Id);
        _nextPlayAt = desk.Seconds + (desk.Character.SchemePauseSeconds * (desk.Rules.LeastPausePerMille + (_random.NextDouble() * (desk.Rules.MostPausePerMille - desk.Rules.LeastPausePerMille))) / 1000d);
        if (move != null)
        {
            _doubts.Know(ploy.Good, move, desk.Seconds, until + card.AfterSeconds);
        }
    }

    private System.Predicate<MatchOrder> IsRefused(IDesk desk)
    {
        double since = desk.Seconds - desk.Rules.RefusedSchemeSeconds;
        return order => _refused.TryGetValue(order, out double at) && at > since;
    }

    /// <summary>True when somebody is about to take one of its Schemes.</summary>
    private static bool IsSearchedSoon(IDesk desk)
    {
        foreach (CardView card in desk.View.Cards)
        {
            if (card.StartsInSeconds > 0f && card.Target.Side == desk.Seat && desk.CardOf(card.Card).EffectOf<TakeHeldScheme>() != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Counts the Schemes others bought lately: whoever bought one is not named, but the Bot knows what it bought itself. It remembers longer than the ticker does.</summary>
    private void CountSold(IDesk desk)
    {
        double since = desk.Seconds - desk.Rules.SchemeMemorySeconds;
        foreach (TickerEntry entry in desk.View.Market?.Ticker ?? [])
        {
            if (entry is SchemeSold && TickRate.SecondsOf(entry.Tick) >= since)
            {
                _sold.Add(entry.Tick);
            }
        }

        _sold.RemoveWhere(tick => TickRate.SecondsOf(tick) < since);
        _bought.RemoveAll(at => at < since);
        _ploys.AroundOthers = SimMath.Max(0, _sold.Count - _bought.Count);
    }

    /// <summary>
    /// Sends somebody to within sight of the HQ of a rival, as nobody can do anything to buildings they never found: the one the Bot buys out, or else the one nobody went to for longest.
    /// </summary>
    private void LookAround(IDesk desk)
    {
        bool isCurious = (desk.Character.MostSchemes > 0 && desk.Seconds >= desk.Character.SchemesFromSeconds) || PatentDirector.LacksBrand(desk);
        if (desk.Rules.VisitSeconds <= 0 || desk.Seconds < _nextVisitAt || !isCurious)
        {
            return;
        }

        BuildingView? goal = null;
        double longest = double.PositiveInfinity;
        foreach (SideView rival in Ploys.RivalsOf(desk))
        {
            foreach (BuildingView building in desk.View.Buildings)
            {
                double at = rival.Side == desk.Target ? double.NegativeInfinity : _visited.GetValueOrDefault(rival.Side, -1d);
                if (building.Side == rival.Side && at < longest && desk.Definitions.GetBuilding(building.Definition).IsHq)
                {
                    (goal, longest) = (building, at);
                }
            }
        }

        _nextVisitAt = desk.Seconds + desk.Rules.VisitSeconds;
        if (goal == null)
        {
            return;
        }

        // On the side of the middle of the Map, where most come from.
        Vector3 before = goal.Position - (Vector3.Normalize(goal.Position) * desk.Rules.VisitMeters);
        if (desk.SendReader(before, 0d))
        {
            _visited[goal.Side] = desk.Seconds;
        }
    }

    /// <summary>Does something about the cards that hurt it, each once, after a while and if it is worth it.</summary>
    private void Answer(IDesk desk, SchemesRecord rules)
    {
        foreach (CardView card in desk.View.Cards)
        {
            if (!card.IsWorking || _answered.Contains(card.Id) || rules.Find(card.Card) is not SchemeRecord scheme
                || !_answers.IsDue(card.Id, desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
            {
                continue;
            }

            double left = card.SecondsLeft ?? scheme.Card.Seconds;
            if (scheme.BuyOffCredits > 0 && desk.EarningsAt(card.Target.Building) * left / 60d > scheme.BuyOffCredits && OwnerIn(desk, card.Target.Building) is SideId side)
            {
                desk.Does(MatchOrder.BuyOffScheme(side, card.Target.Building));
            }
            else if (scheme.Card.EffectOf<EndWhenRead>() is EndWhenRead reading)
            {
                Read(desk, scheme, card, reading, left);
            }

            _answered.Add(card.Id);
        }
    }

    /// <summary>Lets everybody read its Stockpile when its Shares are cheap because of what the ticker says, and a rival has so many that this helps a buyout. No card tells it of the rumour.</summary>
    private void AnswerRumour(IDesk desk)
    {
        if (desk.View.SideOf(desk.Seat)?.Shares is not { PricePerMille: < 1000 } shares || Ploys.MostHeldByRival(desk, shares) < desk.Rules.ContestedShares)
        {
            return;
        }

        foreach (TickerEntry entry in desk.View.Market?.Ticker ?? [])
        {
            if (entry is SideInTrouble trouble && trouble.Of == desk.Seat && _rumours.IsDue(entry.Tick, desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
            {
                _rumours.Never(entry.Tick);
                desk.Does(MatchOrder.OpenBooks(desk.Seat));
            }
        }
    }

    /// <summary>Sends a Worker to a stake of its own that is held up, or to a gate most of whose toll is its own.</summary>
    private static void Read(IDesk desk, SchemeRecord scheme, CardView card, EndWhenRead reading, double left)
    {
        Vector3? place = card.Target.Ground;
        if (scheme.Card.EffectOf<TollFreight>() is TollFreight toll && place is Vector3 gate)
        {
            (int own, _) = desk.FreightPassing(gate, toll.Width);
            place = own * desk.Rules.TollGain * left / scheme.Card.Seconds > desk.EarningsOfAll / SimMath.Max(1, desk.View.SideOf(desk.Seat)?.UnitCount ?? 1) ? place : null;
        }

        foreach (StakeView stake in desk.View.Land?.Stakes ?? [])
        {
            place = stake.Id == card.Target.Stake && desk.View.Controlled.Contains(stake.Side) ? stake.Position : place;
        }

        if (desk.View.TryGetBuilding(card.Target.Building, out BuildingView site) && desk.View.Controlled.Contains(site.Side) && site.Detail?.Builders == 0)
        {
            place = site.Position;
        }

        if (place is Vector3 point)
        {
            desk.SendReader(point, reading.WorkerSeconds + ReadingMargin);
        }
    }

    private static SideId? OwnerIn(IDesk desk, EntityId building) => desk.View.TryGetBuilding(building, out BuildingView view) && desk.View.Controlled.Contains(view.Side) ? view.Side : null;
}
