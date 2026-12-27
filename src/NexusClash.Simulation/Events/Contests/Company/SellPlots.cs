using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Company;

/// <summary>
/// The Company sells the plots with its shops. For <paramref name="OwnerSeconds"/> only the Side whose land it was can have it back, for <paramref name="Dear"/>, and then its shop goes. After that the first of all others to
/// pay <paramref name="Plain"/> has it: the rent, and the look through the window.
/// </summary>
public sealed record SellPlots(Payment Dear, Payment Plain, int OwnerSeconds) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Dear.CanBeMet(goods) && Plain.CanBeMet(goods);

    internal override Contest Create() => new SellPlotsContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Dear.IsSaneIn(mode) && Plain.IsSaneIn(mode) && OwnerSeconds >= 1, owner);
}

/// <summary>Who can buy in a <see cref="SellPlots"/>.</summary>
public enum PlotSalePhase
{
    /// <summary>Only whose land it was.</summary>
    ToOwner = 0,

    /// <summary>Only the others.</summary>
    ToOthers = 1,
}

/// <summary>What became of a plot in a <see cref="SellPlots"/>.</summary>
public enum PlotSaleState
{
    OnSale = 0,

    BoughtBack = 1,

    SoldOn = 2,

    /// <summary>Nobody wanted it, or whose land it was is out of the match.</summary>
    GivenUp = 3,
}

/// <summary>Its parts are the plots: Side is whose land it was, and Most the price now. One buys by naming the number of the part. A Side that bought has a point for each.</summary>
internal sealed class SellPlotsContest(SellPlots rules) : FieldContest, ITakesChoices
{
    private const int ToOwner = (int)PlotSalePhase.ToOwner;
    private const int ToOthers = (int)PlotSalePhase.ToOthers;

    /// <summary>What a plot is.</summary>
    public const int OnSale = (int)PlotSaleState.OnSale;
    public const int BoughtBack = (int)PlotSaleState.BoughtBack;
    public const int SoldOn = (int)PlotSaleState.SoldOn;
    public const int GivenUp = (int)PlotSaleState.GivenUp;

    public override bool IsDecided => Parts.All(plot => plot.State != OnSale);

    private Payment Price => Phase == ToOwner ? rules.Dear : rules.Plain;

    public override void Open(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        story.Arrive(host, host.Places[0]);
        Begin(host, ToOwner, rules.OwnerSeconds);
        Parts.AddRange(story.Plots.Select(plot => new FieldPart(plot.Center, OnSale, plot.Land, rules.Dear.Goods?.Good, Most: rules.Dear.Amount)));
    }

    public override void Tick(IEventHost host)
    {
        if (Phase != ToOwner || !IsPhaseOver(host))
        {
            return;
        }

        Begin(host, ToOthers);
        for (int i = 0; i < Parts.Count; i++)
        {
            Parts[i] = Parts[i] with { Good = rules.Plain.Goods?.Good, Most = rules.Plain.Amount };
        }
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) => choice < 0 || choice >= Parts.Count ? OrderRejection.NotAChoiceThere
        : Parts[choice].State != OnSale ? OrderRejection.TooLateThere
        : host.TeamOf(Parts[choice].Side!.Value) == host.TeamOf(side) != (Phase == ToOwner) ? OrderRejection.NotYoursToSay
        : host.MayPay(side, Price);

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        SideId land = Parts[choice].Side!.Value;
        host.Take(side, Price);
        Score(side, 1);
        if (Phase == ToOwner)
        {
            story.GiveUp(host, land);
            story.Note(host.Event, StoryDeed.PlotBoughtBack, side);
            Parts[choice] = Parts[choice] with { State = BoughtBack };
            return;
        }

        story.SellTo(land, side);
        story.Note(host.Event, StoryDeed.PlotSoldOn, side);
        Parts[choice] = Parts[choice] with { State = SoldOn };
    }

    public override void Close(IEventHost host)
    {
        CompanyStory story = host.StoryAs<CompanyStory>();
        for (int i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].State == OnSale)
            {
                // Nobody wants it: the shop isn't worth the rent any more.
                story.GiveUp(host, Parts[i].Side!.Value);
                story.Note(host.Event, StoryDeed.ShopGivenUp, Parts[i].Side);
                Parts[i] = Parts[i] with { State = GivenUp };
            }
        }

        story.Depart(host);
    }

    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            // The others keep their numbers: an Order that is on its way names the same one.
            for (int i = 0; i < Parts.Count; i++)
            {
                Parts[i] = Parts[i].Side == side && Parts[i].State == OnSale ? Parts[i] with { State = GivenUp } : Parts[i];
            }
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}
