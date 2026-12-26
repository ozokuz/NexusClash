using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// The screen of a Bot: what <see cref="Observer.Observe"/> gives a player in its Seat, looked at now and then (<see cref="BusinessBotRecord.LookSeconds"/>). It stays dark in a match without Schemes, Patents and shocks, where nothing asks for it.
/// </summary>
internal sealed class Sight
{
    private readonly Dictionary<EntityId, double> _speeds = [];
    private readonly Dictionary<EntityId, double> _earned = [];
    private readonly Dictionary<EntityId, double> _crewless = [];
    private double _nextLookAt;

    /// <summary>What it saw last; null while there is nothing to look for.</summary>
    public MatchView? View { get; private set; }

    /// <summary>Looks, when it is time to; false when it isn't.</summary>
    public bool Look(BusinessWorld world)
    {
        Match match = world.Match;
        if (world.Seconds < _nextLookAt || (world.Economy.Schemes == null && world.Economy.Patents == null && !match.HasShocks))
        {
            return false;
        }

        _nextLookAt = world.Seconds + world.Rules.LookSeconds;
        View = Observer.Observe(match, Viewer.Of(world.Seat));
        ReadSpeeds(world, View);
        return true;
    }

    /// <summary>How fast <paramref name="building"/>, one of its own, works under the cards the Bot sees, as a share of its usual speed.</summary>
    public double SpeedOf(EntityId building) => _speeds.GetValueOrDefault(building, 1d);

    /// <summary>What <paramref name="building"/> earned a minute when it last worked as usual.</summary>
    public double EarningsAt(EntityId building) => _earned.GetValueOrDefault(building);

    /// <summary>What it gains a minute when <paramref name="building"/> runs without a crew: a piece of work where nobody was, or a Worker for something else.</summary>
    public double CrewlessGainAt(EntityId building) => _crewless.GetValueOrDefault(building);

    /// <summary>The Raw resource that stands in for others in its factories; null while there is none.</summary>
    public DefinitionId? StandIn { get; private set; }

    /// <summary>Writes down what the work in each building brings now, for those where nothing is wrong. It goes by the prices as they are: what the last piece from an empty Shelf would cost says nothing about a building.</summary>
    /// <param name="lastHand">What a Worker brings a minute that has nothing better to do.</param>
    public void Count(WorkPlan now, MarketOutlook outlook, double lastHand)
    {
        _crewless.Clear();
        for (int i = 0; i < now.Jobs.Count; i++)
        {
            Job job = now.Jobs[i];
            if (SpeedOf(job.Building) == 1d)
            {
                double each = -job.Freight;
                foreach (Pace pace in job.Paces)
                {
                    each += pace.PerMinute * outlook.PriceAt(pace.Good, 0d);
                }

                int hands = now.Hands[i];
                _earned[job.Building] = SimMath.Max(0d, each * hands);
                if (job.HasCrew)
                {
                    _crewless[job.Building] = job.RunsItself ? each : (each * (1 - hands)) + (hands * SimMath.Min(each, lastHand));
                }
            }
        }
    }

    private void ReadSpeeds(IDesk desk, MatchView view)
    {
        _speeds.Clear();
        StandIn = null;
        foreach (CardView card in view.Cards)
        {
            if (card.StartsInSeconds > 0f)
            {
                continue;
            }

            CardRecord record = desk.CardOf(card.Card);
            StandIn = card.Target.Side == desk.Seat && card.IsWorking && record.EffectOf<ReplaceRawGoods>() != null ? card.Named : StandIn;
            double speed = record.EffectOf<StopWork>() != null && card.IsWorking ? 0d
                : record.EffectOf<ChangeSpeed>() is ChangeSpeed change ? (card.IsAfter ? change.AfterPerMille : change.PerMille) / 1000d : 1d;
            SlowSources? slow = card.IsWorking ? record.EffectOf<SlowSources>() : null;
            if (speed == 1d && slow == null)
            {
                continue;
            }

            foreach (BuildingView building in view.Buildings)
            {
                if (!view.Controlled.Contains(building.Side))
                {
                    continue;
                }

                bool isMeant = card.Target.Building == building.Id || card.Target.Side is SideId;
                double factor = isMeant && (card.Target.Side is not SideId side || OwnerOf(view, side) == OwnerOf(view, building.Side)) ? speed
                    : slow != null && ShockSources.GoodOf(building, desk.Definitions) is DefinitionId good && slow.Goods.Contains(good) && !IsCovered(desk, building.Id) ? slow.PerMille / 1000d : 1d;
                if (factor != 1d)
                {
                    _speeds[building.Id] = SpeedOf(building.Id) * factor;
                }
            }
        }
    }

    /// <summary>True when a card has <paramref name="building"/> work on through a shock.</summary>
    public static bool IsCovered(IDesk desk, EntityId building)
    {
        foreach (CardView card in desk.View.Cards)
        {
            if (card.Target.Building == building && desk.CardOf(card.Card).EffectOf<WorkThroughShocks>() != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whoever <paramref name="side"/> belongs to: itself unless somebody bought it.</summary>
    public static SideId OwnerOf(MatchView view, SideId side) => view.SideOf(side)?.Owner ?? side;
}
