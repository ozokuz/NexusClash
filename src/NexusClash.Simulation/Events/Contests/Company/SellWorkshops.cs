using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Company;

/// <summary>
/// The Company is bankrupt. Each of its workshops goes to whoever bids most, which may be the rival of the Side beside whose HQ it stands. Everybody sees the bids: the first for each is <paramref name="Start"/>, each
/// further one <paramref name="Step"/> more, and all are sold once nobody bid for <paramref name="LastCallSeconds"/>.
/// </summary>
public sealed record SellWorkshops(Payment Start, int Step, int LastCallSeconds) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Start.CanBeMet(goods);

    internal override Contest Create() => new SellWorkshopsContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Start.IsSaneIn(mode) && Step >= 1 && LastCallSeconds >= 1, owner);
}

/// <summary>What became of a workshop in a <see cref="SellWorkshops"/>.</summary>
public enum WorkshopState
{
    ForSale = 0,
    Sold = 1,

    /// <summary>The Side beside whose HQ it stood is out of the match, and it went with that.</summary>
    Gone = 2,
}

/// <summary>
/// Its parts are the workshops: Side is whoever leads, Count its bid and Most what the next one has to be. One bids by naming the number of the part. Goods are given with the bid and come back when it is topped; Credits are only
/// promised.
/// </summary>
internal sealed class SellWorkshopsContest(SellWorkshops rules) : FieldContest, ITakesChoices, IHoldsBids
{
    private const int LastCall = 1;
    private const int Over = 2;

    private const int ForSale = (int)WorkshopState.ForSale;
    private const int IsSold = (int)WorkshopState.Sold;
    private const int Gone = (int)WorkshopState.Gone;

    /// <summary>Beside whose HQ each part is.</summary>
    private readonly List<SideId> _lands = [];

    public override bool IsDecided => Phase == Over;

    public override void Open(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        story.Arrive(host, host.Places[0]);
        story.Note(host.Event, StoryDeed.CompanyBankrupt);
        story.Dismiss(host);
        foreach (CompanyPlot plot in story.Plots)
        {
            Parts.Add(new FieldPart(plot.Center, Good: rules.Start.Goods?.Good, Most: rules.Start.Amount));
            _lands.Add(plot.Land);
        }
    }

    public override void Tick(IEventHost host)
    {
        if (Parts.TrueForAll(lot => lot.State == Gone) || IsPhaseOver(host))
        {
            Begin(host, Over);
        }
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) => choice < 0 || choice >= Parts.Count ? OrderRejection.NotAChoiceThere
        : IsDecided || Parts[choice].State != ForSale ? OrderRejection.TooLateThere
        : Parts[choice].Side is SideId leader && host.TeamOf(leader) == host.TeamOf(side) ? OrderRejection.NoBidsNow
        : host.MayPay(side, rules.Start.WithAmount(Parts[choice].Most));

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        FieldPart lot = Parts[choice];
        LetGo(host, lot);
        SideId bidder = host.PurseOf(side);
        if (rules.Start.Goods != null)
        {
            host.Take(bidder, rules.Start.WithAmount(lot.Most));
        }

        Parts[choice] = lot with { Side = bidder, Count = lot.Most, Most = lot.Most + rules.Step };
        Begin(host, LastCall, rules.LastCallSeconds);
    }

    /// <summary>Whoever led has its Goods back.</summary>
    private void LetGo(IEventHost host, FieldPart lot)
    {
        if (rules.Start.Goods is GoodAmount goods && lot.Side is SideId leader)
        {
            host.GiveBack(leader, goods.Good, lot.Count);
        }
    }

    public Credits PromisedBy(SideId side) => rules.Start.Goods != null ? default : Credits.Of(Parts.Where(lot => lot.State == ForSale && lot.Side == side).Sum(lot => lot.Count));

    public override int HeldOf(SideId side, DefinitionId good) => rules.Start.Goods is GoodAmount goods && goods.Good == good ? Parts.Where(lot => lot.State == ForSale && lot.Side == side).Sum(lot => lot.Count) : 0;

    public override void Close(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == Gone)
            {
                continue;
            }

            if (Parts[i].Side is not SideId buyer)
            {
                story.GiveUp(host, _lands[i]);
                continue;
            }

            Parts[i] = Parts[i] with { State = IsSold };
            if (rules.Start.Goods == null)
            {
                host.Take(buyer, rules.Start.WithAmount(Parts[i].Count));
            }

            story.HandOver(host, _lands[i], buyer);
            story.Note(host.Event, StoryDeed.WorkshopSold, buyer);
            Score(buyer, 1);
        }

        story.Depart(host);
        Begin(host, Over);
    }

    public override void Leave(IEventHost host, SideId side)
    {
        for (int i = 0; i < Parts.Count; i++)
        {
            // One that was bought pays out of its owner's purse from now on, who bids for itself.
            if (Parts[i].Side == side)
            {
                LetGo(host, Parts[i]);
                Parts[i] = Parts[i] with { Side = null, Count = 0, Most = rules.Start.Amount };
            }

            if (_lands[i] == side && host.IsOut(side))
            {
                // The others keep their numbers: an Order that is on its way names the same one.
                LetGo(host, Parts[i]);
                Parts[i] = Parts[i] with { State = Gone, Side = null, Count = 0 };
            }
        }
    }

    protected override void WalkMore(IStateWalker walker) => Story.WalkSides(walker, _lands);
}
