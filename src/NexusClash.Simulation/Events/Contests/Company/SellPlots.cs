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

/// <summary>Its parts are the plots: Side is whose land it was, and Most the price now. One buys by naming the number of the part. A Side that bought has a point for each.</summary>
internal sealed class SellPlotsContest(SellPlots rules) : FieldContest, ITakesChoices
{
    private const int ToOwner = 0;
    private const int ToOthers = 1;

    /// <summary>What a plot is.</summary>
    public const int OnSale = 0;
    public const int BoughtBack = 1;
    public const int SoldOn = 2;
    public const int GivenUp = 3;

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
            Parts.RemoveAll(part => part.Side == side);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}
