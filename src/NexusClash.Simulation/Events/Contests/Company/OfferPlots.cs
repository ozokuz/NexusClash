using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests.Company;

/// <summary>
/// The Company offers each Side <paramref name="Price"/> for a plot of <paramref name="Cells"/> by <paramref name="Cells"/> beside its HQ, or, where <paramref name="IsLastPlot"/>, only the first that signs. One signs from
/// anywhere, everybody sees who did, and nothing takes it back.
/// </summary>
public sealed record OfferPlots(Payment Price, int Cells, bool IsLastPlot = false) : ContestRules
{
    internal override bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Price.CanBeMet(goods);

    internal override Contest Create() => new OfferPlotsContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Price = Prize.Of(Price, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Price.IsSaneIn(mode) && Cells >= 3, owner);
}

/// <summary>What becomes of the plot beside an HQ in an <see cref="OfferPlots"/>.</summary>
public enum PlotState
{
    Free = 0,

    Signed = 1,

    /// <summary>Beside that HQ there is no room for one.</summary>
    NoRoom = 2,
}

/// <summary>Its first part is the table, and each of the others the plot beside one HQ. A Side has a point when it signed.</summary>
internal sealed class OfferPlotsContest(OfferPlots rules) : FieldContest, ITakesChoices
{
    /// <summary>What one says to sell.</summary>
    public const int Sign = 1;

    /// <summary>What a plot is.</summary>
    public const int Free = (int)PlotState.Free;
    public const int Signed = (int)PlotState.Signed;

    /// <summary>Beside that HQ there is no room for one.</summary>
    public const int NoRoom = (int)PlotState.NoRoom;

    public override bool IsDecided => rules.IsLastPlot ? Plots.Any(plot => plot.State == Signed) : Plots.Any(plot => plot.State == Signed) && Plots.All(plot => plot.State != Free);

    private IEnumerable<FieldPart> Plots => Parts.Skip(1);

    public override void Open(IEventHost host)
    {
        host.StoryAs<CompanyStory>().Arrive(host, host.Places[0]);
        Parts.Add(new FieldPart(host.Places[0], Good: rules.Price.Goods?.Good, Most: rules.Price.Amount));
        foreach (SideId side in host.Sides.Where(side => !host.IsOut(side)))
        {
            Parts.Add(Survey(host, side));
        }
    }

    private FieldPart Survey(IEventHost host, SideId side) => host.FindPlot(side, rules.Cells, host.StoryAs<CompanyStory>().PlotReach) is Vector3 plot ? new FieldPart(plot, Free, side) : new FieldPart(host.HomeOf(side) ?? host.Places[0], NoRoom, side);

    public override void Tick(IEventHost host)
    {
        if (host.Tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        // Somebody built there meanwhile, or made room.
        for (int i = 1; i < Parts.Count; i++)
        {
            if ((Parts[i].State == Free && !host.IsPlotFree(Parts[i].Place, rules.Cells)) || (Parts[i].State == NoRoom && host.Tick % (10 * TickRate.TicksPerSecond) == 0))
            {
                Parts[i] = Survey(host, Parts[i].Side!.Value);
            }
        }
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) => choice != Sign ? OrderRejection.NotAChoiceThere
        : IsDecided || Plots.All(plot => plot.Side != side || plot.State != Free) ? OrderRejection.TooLateThere
        : host.IsPlotFree(Plots.First(plot => plot.Side == side).Place, rules.Cells) ? OrderRejection.None : OrderRejection.TooLateThere;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        int index = Parts.FindIndex(1, part => part.Side == side);
        Parts[index] = Parts[index] with { State = Signed };
        Score(side, 1);
        host.StoryAs<CompanyStory>().Buy(host.Event, side, Parts[index].Place);
        host.Give(side, rules.Price);
    }

    public override void Close(IEventHost host)
    {
        if (!rules.IsLastPlot)
        {
            host.StoryAs<CompanyStory>().Decide(Plots.Count(plot => plot.State == Signed), Plots.All(plot => plot.State != Free));
        }
    }

    public override void Leave(IEventHost host, SideId side)
    {
        if (host.IsOut(side))
        {
            Parts.RemoveAll(part => part.Side == side);
            Sides.RemoveAll(each => each.Side == side);
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
    }
}
