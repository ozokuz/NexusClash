using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Choose in secret what to bring: each Side shows one crate of <paramref name="Amount"/> of a Good that is on the Market, under a cloth. Rivals see that something came, but not what until the Close. The crate with the
/// finest Good, the one that normally costs most, wins, but only if nobody else brought the same, partners included. Of two that cost the same the one shown first wins. The judges keep all of it.
/// It is decided once everybody who still plays has shown something.
/// </summary>
public sealed record ShowInSecret(int Amount) : ContestRules
{
    internal override Contest Create() => new ShowInSecretContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && Amount >= 1, owner);
}

/// <summary>What <paramref name="Side"/> brought; without the Good for whoever may not know it yet.</summary>
public readonly record struct ShownCrate(SideId Side, DefinitionId? Good);

/// <summary>How a <see cref="ShowInSecret"/> stands.</summary>
/// <param name="Crates">In the order they came.</param>
/// <param name="Finest">Who has the finest that nobody else has; null for nobody, or while the viewer may not know.</param>
public sealed record ShowInSecretView(ValueList<ShownCrate> Crates, SideId? Finest) : ContestView
{
    internal static ShowInSecretView Walk(IStateWalker walker, ShowInSecretView? view)
    {
        ValueList<ShownCrate> crates = walker.WalkAll(view?.Crates, crate =>
        {
            SideId side = crate.Side;
            bool isKnown = crate.Good != null;
            DefinitionId good = crate.Good ?? default;
            walker.Walk(ref side);
            walker.Walk(ref isKnown);
            if (isKnown)
            {
                walker.Walk(ref good);
            }

            return new ShownCrate(side, isKnown ? good : null);
        });
        SideId finest = view?.Finest ?? SideId.Neutral;
        walker.Walk(ref finest);
        return new ShowInSecretView(crates, finest == SideId.Neutral ? null : finest);
    }
}

/// <summary>Plays a <see cref="ShowInSecret"/>.</summary>
internal sealed class ShowInSecretContest(ShowInSecret rules) : Contest, ITakesDeliveries
{
    private readonly record struct Shown(SideId Side, DefinitionId Good);

    /// <summary>In the order they came.</summary>
    private readonly List<Shown> _crates = [];

    private bool _isDecided;

    public int PerTrip => rules.Amount;

    /// <summary>A crate is full or it is none.</summary>
    public int LeastPerTrip => rules.Amount;

    public override bool IsDecided => _isDecided;

    public override void Open(IEventHost host)
    {
    }

    public override void Tick(IEventHost host) => _isDecided = host.Sides.All(side => host.IsOut(side) || HasShown(side));

    public bool Wants(IEventHost host, DefinitionId good) => host.Trades(good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => HasShown(side) ? 0 : rules.Amount;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount) => _crates.Add(new Shown(side, good));

    public override int HeldOf(SideId side, DefinitionId good) => _crates.Contains(new Shown(side, good)) ? rules.Amount : 0;

    /// <summary>A Side that was bought still shows what it brought. One that is out no longer does, so it stands in nobody's way.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            _crates.RemoveAll(crate => crate.Side == side);
        }
    }

    public override ContestResult Result(IEventHost host)
    {
        Shown? finest = FinestOf(host);
        return new ContestResult(
        [
            .. _crates.Where(crate => crate == finest).Select(crate => new ContestStanding(crate.Side, rules.Amount, 1)),
            .. _crates.Where(crate => crate != finest).Select(crate => new ContestStanding(crate.Side, rules.Amount, finest is Shown won && host.TeamOf(won.Side) == host.TeamOf(crate.Side) ? 1 : 2)),
        ])
        {
            Goods = [.. _crates.Select(crate => crate.Good).Distinct()],
            Lot = finest is Shown shown ? new GoodAmount(shown.Good, rules.Amount) : null,
        };
    }

    public override ContestView View(IEventHost host, SideId? seat) => new ShowInSecretView(
        [.. _crates.Select(crate => new ShownCrate(crate.Side, seat is not SideId viewer || host.TeamOf(viewer) == host.TeamOf(crate.Side) ? crate.Good : null))],
        seat == null ? FinestOf(host)?.Side : null);

    public override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isDecided);
        Match.WalkList<Shown>(walker, _crates, crate =>
        {
            SideId side = crate.Side;
            DefinitionId good = crate.Good;
            walker.Walk(ref side);
            walker.Walk(ref good);
            return new Shown(side, good);
        });
    }

    private bool HasShown(SideId side) => _crates.Exists(crate => crate.Side == side);

    private Shown? FinestOf(IEventHost host)
    {
        Shown? finest = null;
        foreach (Shown crate in _crates)
        {
            if (_crates.Count(other => other.Good == crate.Good) == 1 && (finest is not Shown best || host.NormalPriceOf(crate.Good) > host.NormalPriceOf(best.Good)))
            {
                finest = crate;
            }
        }

        return finest;
    }
}
