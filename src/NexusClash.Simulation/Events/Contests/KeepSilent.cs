using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Hold back together: nobody may sell one Good until the Close, and the first who does ends it for everybody. The Good is one that Sides of the most Teams sold in the <paramref name="LatelySeconds"/> before the Call.
/// For the first <paramref name="GraceSeconds"/> a sale does no harm. Then one of <paramref name="Steps"/>, which make the Good dearer, is played every <paramref name="StepSeconds"/>, and all of them end with the event.
/// </summary>
public sealed record KeepSilent(int LatelySeconds, int GraceSeconds, int StepSeconds, ValueList<CardRecord> Steps) : ContestRules
{
    internal override IEnumerable<CardRecord> Cards => Steps;

    internal override Contest Create() => new KeepSilentContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        foreach (CardRecord step in Steps)
        {
            step.RequireSane(owner);
        }

        Require(mode.Economy != null && LatelySeconds >= 1 && GraceSeconds >= 0 && StepSeconds >= 1 && Steps.All(step => step.Target == CardTargetKind.Good && step.Seconds == 0), owner);
    }
}

/// <summary>How a <see cref="KeepSilent"/> stands.</summary>
/// <param name="Good">What nobody may sell; null when there was none.</param>
/// <param name="GraceSeconds">How long one may still sell it.</param>
/// <param name="Steps">How often it got dearer so far.</param>
/// <param name="Sellers">Who sold it and ended the event; empty while all are quiet.</param>
public sealed record KeepSilentView(DefinitionId? Good, int GraceSeconds, int Steps, ValueList<SideId> Sellers) : ContestView
{
    internal static KeepSilentView Walk(IStateWalker walker, KeepSilentView? view)
    {
        DefinitionId good = view?.Good ?? default;
        int graceSeconds = view?.GraceSeconds ?? 0;
        int steps = view?.Steps ?? 0;
        walker.Walk(ref good);
        walker.Walk(ref graceSeconds);
        walker.Walk(ref steps);
        return new KeepSilentView(good == default ? null : good, graceSeconds, steps, walker.WalkAll(view?.Sellers, side =>
        {
            walker.Walk(ref side);
            return side;
        }));
    }
}

/// <summary>Plays a <see cref="KeepSilent"/>.</summary>
internal sealed class KeepSilentContest(KeepSilent rules) : Contest
{
    private readonly List<SideId> _sellers = [];
    private readonly List<EntityId> _cards = [];
    private DefinitionId _good;
    private long _bindsAt;
    private int _steps;

    public override bool IsDecided => _sellers.Count > 0 || _good == default;

    public override void Open(IEventHost host)
    {
        _bindsAt = host.Tick + (rules.GraceSeconds * TickRate.TicksPerSecond);
        List<(DefinitionId Good, int Teams)> sold =
        [
            .. host.Sides.SelectMany(side => host.SoldLately(side, rules.LatelySeconds).Select(good => (Good: good, Team: host.TeamOf(side)))).Distinct()
                .GroupBy(sale => sale.Good).Select(sale => (sale.Key, sale.Count())),
        ];
        DefinitionId[] goods = sold.Count > 0 ? [.. sold.Where(good => good.Teams == sold.Max(each => each.Teams)).Select(good => good.Good)] : [.. host.GoodsForAll(1, int.MaxValue)];
        _good = goods.Length > 0 ? host.Random.Pick(goods) : default;
    }

    public override void Tick(IEventHost host)
    {
        if (IsDecided)
        {
            // Whoever sells next no longer has the high price.
            foreach (EntityId card in _cards)
            {
                host.EndCard(card);
            }

            _cards.Clear();
        }
        else if (_steps < rules.Steps.Count && host.Tick >= _bindsAt + (_steps * rules.StepSeconds * TickRate.TicksPerSecond))
        {
            _cards.Add(host.PlayCardMeanwhile(rules.Steps[_steps], _good));
            _steps++;
        }
    }

    public override void Sold(IEventHost host, SideId side, DefinitionId good)
    {
        if (good == _good && host.Tick >= _bindsAt && !_sellers.Contains(side))
        {
            _sellers.Add(side);
        }
    }

    /// <summary>Everybody who still plays did it together, or nobody did.</summary>
    public override ContestResult Result(IEventHost host) => new(IsDecided ? [] : [.. host.Sides.Where(side => !host.IsOut(side)).Select(side => new ContestStanding(side, 1, 1))])
    {
        IsFailed = IsDecided,
        Goods = _good == default ? [] : [_good],
    };

    public override ContestView View(IEventHost host, SideId? seat) => new KeepSilentView(
        _good == default ? null : _good, (int)((SimMath.Max(0L, _bindsAt - host.Tick) + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond), _steps, [.. _sellers]);

    public override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _good);
        walker.Walk(ref _bindsAt);
        walker.Walk(ref _steps);
        Match.WalkList<SideId>(walker, _sellers, side =>
        {
            walker.Walk(ref side);
            return side;
        });
        Match.WalkList<EntityId>(walker, _cards, card =>
        {
            walker.Walk(ref card);
            return card;
        });
    }
}
