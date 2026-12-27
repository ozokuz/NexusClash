using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Hold least: one Good is drawn at the Call, among those everybody can make and that cost <paramref name="LeastPrice"/> to <paramref name="MostPrice"/> Credits, and everybody sees how much of it each Side has.
/// Whoever has least at the end comes first. Only a Team that works with the Good counts, by a building that gathers, makes or uses it. Partners are counted together, as they could else hide it with each other.
/// <paramref name="Walker"/> goes round between the HQs meanwhile, for the look of it.
/// </summary>
public sealed record HoldLeast(int LeastPrice, int MostPrice, DefinitionId Walker) : ContestRules
{
    internal override IEnumerable<DefinitionId> Walkers => [Walker];

    internal override Contest Create() => new HoldLeastContest(this);

    internal override bool CanOpen(IEventHost host) => host.GoodsForAll(LeastPrice, MostPrice).Count > 0;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && LeastPrice >= 1 && MostPrice >= LeastPrice, owner);
}

/// <summary>What a Side has of the counted Good.</summary>
/// <param name="Counts">False for one that has nothing to do with the Good, and for one that is out.</param>
public readonly record struct CountedSide(SideId Side, int Amount, bool Counts);

/// <summary>How a <see cref="HoldLeast"/> stands.</summary>
/// <param name="Good">Null when there was no Good to count.</param>
public sealed record HoldLeastView(DefinitionId? Good, ValueList<CountedSide> Sides) : ContestView
{
    internal static HoldLeastView Walk(IStateWalker walker, HoldLeastView? view)
    {
        DefinitionId? good = view?.Good;
        walker.Walk(ref good);
        return new HoldLeastView(good, walker.WalkAll(view?.Sides, each =>
        {
            SideId side = each.Side;
            int amount = each.Amount;
            bool counts = each.Counts;
            walker.Walk(ref side);
            walker.Walk(ref amount);
            walker.Walk(ref counts);
            return new CountedSide(side, amount, counts);
        }));
    }
}

/// <summary>Plays a <see cref="HoldLeast"/>.</summary>
internal sealed class HoldLeastContest(HoldLeast rules) : Contest
{
    private DefinitionId? _good;

    public override void Open(IEventHost host)
    {
        // Best one that somebody could lose something of; else one that at least two Teams work with; without that there is nothing to count.
        DefinitionId[] shared = [.. host.GoodsForAll(rules.LeastPrice, rules.MostPrice).Where(good => TeamsWith(host, good) >= 2)];
        DefinitionId[] held = [.. shared.Where(good => host.Sides.Any(side => !host.IsOut(side) && host.AmountOf(side, good) > 0))];
        _good = shared.Length == 0 ? null : host.Random.Pick(held.Length > 0 ? held : shared);
        Vector3[] homes = [.. host.Sides.Where(side => !host.IsOut(side)).Select(host.HomeOf).OfType<Vector3>().Select(host.OpenPlaceNear)];
        if (_good != null && homes.Length > 0)
        {
            host.Direct(host.SendOut(rules.Walker, homes[0]), NeutralGoal.WalkRoute([.. homes], loops: true));
        }
    }

    public override bool IsDecided => _good == null;

    public override ContestResult Result(IEventHost host)
    {
        CountedSide[] counted = [.. Count(host).Where(each => each.Counts)];
        Dictionary<TeamId, int> teams = [];
        foreach (CountedSide each in counted)
        {
            teams[host.TeamOf(each.Side)] = teams.GetValueOrDefault(host.TeamOf(each.Side)) + each.Amount;
        }

        // One Team alone was counted against nobody.
        return new ContestResult(teams.Count < 2 ? []
            : [
                .. counted.Select(each => new ContestStanding(each.Side, each.Amount, 1 + teams.Values.Count(other => other < teams[host.TeamOf(each.Side)])))
                    .OrderBy(standing => standing.Rank).ThenBy(standing => standing.Side),
            ])
        {
            Goods = _good is DefinitionId good ? [good] : [],
        };
    }

    /// <summary>Everybody sees all of it: that is what the count is about.</summary>
    public override ContestView View(IEventHost host, SideId? seat) => new HoldLeastView(_good, [.. Count(host)]);

    public override void Walk(IStateWalker walker) => walker.Walk(ref _good);

    private IEnumerable<CountedSide> Count(IEventHost host) => _good is not DefinitionId good ? []
        : host.Sides.Select(side => new CountedSide(side, host.AmountOf(side, good), !host.IsOut(side) && host.Sides.Any(other => host.TeamOf(other) == host.TeamOf(side) && host.WorksWith(other, good))));

    private static int TeamsWith(IEventHost host, DefinitionId good) => host.Sides.Where(side => !host.IsOut(side) && host.WorksWith(side, good)).Select(host.TeamOf).Distinct().Count();
}
